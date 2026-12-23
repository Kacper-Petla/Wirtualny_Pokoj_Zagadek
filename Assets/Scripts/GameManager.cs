using LZWPCore;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public enum AudioMuteMode
{
    AllEnabled = 0,
    MuteVoices = 1,
    MuteAll = 2
}

public class GameManager : NetworkBehaviour
{
    public static GameManager Instance { get; private set; }

    [SerializeField] private RoomController[] rooms;

    [SerializeField] private Transform playerTransform;

    [SerializeField] private NotebookController notebook;
    [SerializeField] private GameObject calculator;

    [SerializeField] private Transform defaultNotebookSocket;
    [SerializeField] private Transform defaultCalculatorSocket;

    public readonly NetworkVariable<int> CurrentRoomIndex = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<bool> SkipTutorial = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<AudioMuteMode> AudioMode = new(
        AudioMuteMode.AllEnabled,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<int> WrongAnswersCount = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public readonly NetworkVariable<float> FinalGameTime = new(
        0f,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private float elapsedGameTime = 0f;
    private bool isTimerRunning = false;


    private bool isNotebookAtDefault = true;
    private bool isCalculatorAtDefault = true;

    private void Update()
    {
        if (!IsServer || !isTimerRunning) return;

        elapsedGameTime += Time.deltaTime;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        CurrentRoomIndex.OnValueChanged += HandleRoomIndexChanged;
        AudioMode.OnValueChanged += HandleAudioModeChanged;

        ApplyAudioListenerState(AudioMode.Value);
    }

    public override void OnNetworkDespawn()
    {
        CurrentRoomIndex.OnValueChanged -= HandleRoomIndexChanged;
        AudioMode.OnValueChanged -= HandleAudioModeChanged;
    }

    public void CycleAudioMode()
    {
        if (!IsServer) return;

        int nextMode = ((int)AudioMode.Value + 1) % 3;
        AudioMode.Value = (AudioMuteMode)nextMode;
    }

    private void HandleAudioModeChanged(AudioMuteMode oldMode, AudioMuteMode newMode)
    {
        ApplyAudioListenerState(newMode);
    }

    private void ApplyAudioListenerState(AudioMuteMode mode)
    {
        // Wycisza globalnie ca³¹ grê tylko w trybie MuteAll
        AudioListener.pause = (mode == AudioMuteMode.MuteAll);
    }

    public void ToggleSkipTutorial()
    {
        if (!IsServer) return;
        SkipTutorial.Value = !SkipTutorial.Value;
    }

    public void StartGame()
    {
        if (!IsServer) return;
        if (CurrentRoomIndex.Value != 0) return;

        WrongAnswersCount.Value = 0;
        elapsedGameTime = 0f;
        isTimerRunning = false;
        FinalGameTime.Value = 0f;

        int targetRoom = SkipTutorial.Value ? 2 : 1;

        if (rooms != null && targetRoom < rooms.Length)
        {
            CurrentRoomIndex.Value = targetRoom;
        }
    }

    public void GoToNextRoom()
    {
        if (!IsServer) return;

        int nextIndex = CurrentRoomIndex.Value + 1;
        if (rooms == null || nextIndex >= rooms.Length)
        {
            return;
        }
        CurrentRoomIndex.Value = nextIndex;
    }

    private void HandleRoomIndexChanged(int previousIndex, int newIndex)
    {
        if (rooms == null || previousIndex < 0 || previousIndex >= rooms.Length || newIndex >= rooms.Length) return;

        RoomController currentRoom = rooms[previousIndex];
        RoomController targetRoom = rooms[newIndex];

        if (currentRoom == null || targetRoom == null) return;

        Vector3 offset = targetRoom.RoomAnchor.position - currentRoom.RoomAnchor.position;

        ShiftPlayer(offset, targetRoom.RoomAnchor.rotation);
        targetRoom.OnRoomEntered();

        if (IsServer)
        {
            if (newIndex == 2 && !isTimerRunning && FinalGameTime.Value <= 0f)
            {
                elapsedGameTime = 0f;
                isTimerRunning = true;
            }

            InitRoomTools(newIndex);
        }
    }

    private void InitRoomTools(int roomIdx)
    {
        if (!IsServer || rooms == null || roomIdx >= rooms.Length) return;

        RoomController currentRoom = rooms[roomIdx];

        if (notebook != null)
        {
            notebook.LoadRoomHints(currentRoom.HintPages);
        }

        isNotebookAtDefault = true;
        isCalculatorAtDefault = true;

        if (notebook != null && defaultNotebookSocket != null)
        {
            SnapToolToSocket(notebook.gameObject, defaultNotebookSocket);
        }

        if (calculator != null && defaultCalculatorSocket != null)
        {
            SnapToolToSocket(calculator, defaultCalculatorSocket);
        }
    }

    public void ToggleNotebookSocket()
    {
        if (!IsServer)
        {
            return;
        }

        if (notebook == null) return;
        RoomController currentRoom = rooms[CurrentRoomIndex.Value];

        if (isNotebookAtDefault)
        {
            if (currentRoom != null && currentRoom.NotebookSocket != null)
            {
                SnapToolToSocket(notebook.gameObject, currentRoom.NotebookSocket);
                isNotebookAtDefault = false;
            }
        }
        else
        {
            if (defaultNotebookSocket != null)
            {
                SnapToolToSocket(notebook.gameObject, defaultNotebookSocket);
                isNotebookAtDefault = true;
            }
        }
    }

    public void ToggleCalculatorSocket()
    {
        if (!IsServer)
        {
            return;
        }

        if (calculator == null) return;
        RoomController currentRoom = rooms[CurrentRoomIndex.Value];

        if (isCalculatorAtDefault)
        {
            if (currentRoom != null && currentRoom.CalculatorSocket != null)
            {
                SnapToolToSocket(calculator, currentRoom.CalculatorSocket);
                isCalculatorAtDefault = false;
            }
        }
        else
        {
            if (defaultCalculatorSocket != null)
            {
                SnapToolToSocket(calculator, defaultCalculatorSocket);
                isCalculatorAtDefault = true;
            }
        }
    }

    private void SnapToolToSocket(GameObject tool, Transform socket)
    {
        tool.transform.position = socket.position;
        tool.transform.rotation = socket.rotation;

        if (tool.TryGetComponent<NetworkObject>(out var netObj))
        {
            SyncToolPositionClientRpc(netObj, socket.position, socket.rotation);
        }
    }

    [ClientRpc]
    private void SyncToolPositionClientRpc(NetworkObjectReference toolRef, Vector3 pos, Quaternion rot)
    {
        if (toolRef.TryGet(out var netObj))
        {
            if (netObj.TryGetComponent<Rigidbody>(out var rb))
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            netObj.transform.position = pos;
            netObj.transform.rotation = rot;
        }
    }

    
    private void ShiftPlayer(Vector3 offset, Quaternion targetRotation)
    {
        Transform target = playerTransform != null 
            ? playerTransform 
            : (LzwpCoreOrigin.Instance != null ? LzwpCoreOrigin.Instance.transform : null);

        if (target == null)
        {
            Debug.LogError("[GameManager] Brak referencji do gracza/kamery oraz brak LzwpCoreOrigin w scenie!");
            return;
        }

        bool isLzwpOrigin = LzwpCoreOrigin.Instance != null && target == LzwpCoreOrigin.Instance.transform;

        if (isLzwpOrigin && !IsServer)
        {
            return;
        }

        if (target.TryGetComponent<LzwpCoreMovementController>(out var lzwpMovement))
        {
            lzwpMovement.Teleport(target.position + offset, targetRotation);
            return;
        }

        CharacterController cc = target.GetComponent<CharacterController>();
        if (cc == null) cc = target.GetComponentInChildren<CharacterController>();

        if (cc != null) cc.enabled = false;

        Rigidbody rb = target.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.position += offset;
            rb.rotation = targetRotation;
        }

        target.position += offset;
        target.rotation = targetRotation;

        if (cc != null) cc.enabled = true;
    }
     
    public RoomController GetRoom(int index)
    {
        if (rooms != null && index >= 0 && index < rooms.Length)
        {
            return rooms[index];
        }
        return null;
    }

    public void RegisterWrongAnswer()
    {
        if (!IsServer) return;

        WrongAnswersCount.Value++;
    }

    public float StopAndGetGameTime()
    {
        if (IsServer)
        {
            if (isTimerRunning)
            {
                isTimerRunning = false;
                FinalGameTime.Value = elapsedGameTime;
            }
            return FinalGameTime.Value;
        }

        return FinalGameTime.Value > 0f ? FinalGameTime.Value : elapsedGameTime;
    }
}