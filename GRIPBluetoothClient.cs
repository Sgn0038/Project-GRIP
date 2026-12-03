using Godot;

// Describes the current connection stage without depending on interface labels.
public enum GRIPConnectionState
{
	Initializing, Available, Scanning, Connecting, Connected, Disconnected, GloveNotFound, Unavailable, Failed
}

// Handles the glove's Bluetooth connection and byte transfer.
public partial class GRIPBluetoothClient : Node
{
	// Define BLE service UUID as a constant
	public const string ServiceUuid = "4faac1ea-1841-4c5a-a838-a384a8c4d357";

	// Define BLE characteristic UUID as a constant
	public const string CharacteristicUuid = "beb5483e-36e1-4688-b7f5-ea07361b26a8";

	// Define advertised name as a constant
	public const string DeviceName = "Haptic_Glove_ESP32";

	// Stores the BluetoothManager object provided by the GDBLE plugin.
	private Node _bluetoothManager;

	// Stores the BLE device object used to communicate with the glove.
	private RefCounted _targetDevice;

	// Stores the glove address found during the current scan.
	private string _targetDeviceAddress = "";

	// Tracks initialization, scanning, and connection attempts.
	private bool _isAdapterInitialized;
	private bool _isScanning;
	private bool _isConnecting;

	// Stores the current connection stage for other components to inspect.
	public GRIPConnectionState State { get; private set; } = GRIPConnectionState.Disconnected;

	// Reports connection stages without changing interface labels directly.
	public event System.Action<GRIPConnectionState> StateChanged;
	public event System.Action Connected; // Reports a successful glove connection.
	public event System.Action<string> ConnectionFailed; // Reports a failed glove connection attempt.

	// Reports when the glove disconnects.
	public event System.Action Disconnected;

	// Passes incoming bytes and their characteristic UUID to the communication component.
	public event System.Action<string, byte[]> CharacteristicRead;
	public event System.Action<string, byte[]> CharacteristicNotified;

	// Reports the operation name and error when a Bluetooth operation fails.
	public event System.Action<string, string> OperationFailed;

	// Reports whether the plugin's Bluetooth manager has been created.
	public bool IsManagerAvailable => _bluetoothManager != null;

	// Creates the Bluetooth manager, registers callbacks, and starts initialization.
	public bool Initialize()
	{
		// Stop here if the bluetooth manager class is unavailable.
		if (!ClassDB.ClassExists("BluetoothManager"))
		{
			GD.Print("BluetoothManager is unavailable.");
			SetState(GRIPConnectionState.Unavailable);
			return false;
		}

		Variant managerVariant = ClassDB.Instantiate("BluetoothManager");
		_bluetoothManager = managerVariant.As<Node>();

		// Add manager to the scene.
		AddChild(_bluetoothManager);

		// Receive the result of bluetooth adapter initialization.
		_bluetoothManager.Connect("adapter_initialized", Callable.From<bool, string>(OnAdapterInitialized));

		// Receive information about each device found during scan.
		_bluetoothManager.Connect("device_discovered", Callable.From<Godot.Collections.Dictionary>(OnDeviceDiscovered));

		// Handle the end of scanning.
		_bluetoothManager.Connect("scan_stopped", Callable.From(OnScanStopped));

		// Begin initialization after manager callbacks are registered.
		SetState(GRIPConnectionState.Initializing);
		_bluetoothManager.Call("initialize");

		return true;
	}

	// Scans for the glove and connects automatically after scanning finishes.
	public void ScanAndConnect(double duration = 10.0)
	{
		// Wait until adapter initialization has succeeded.
		if (!_isAdapterInitialized)
		{
			GD.Print("Bluetooth is not ready to scan.");
			return;
		}

		// Prevent overlapping scans or connection attempts.
		if (_isScanning || _isConnecting || IsConnected())
		{
			GD.Print("A scan, connection attempt, or glove connection is already active.");
			return;
		}

		// Clear the previously saved result so that the scan must discover the glove again.
		_targetDeviceAddress = "";
		_isScanning = true;
		SetState(GRIPConnectionState.Scanning);
		GD.Print("Starting BLE scan...");
		_bluetoothManager.Call("start_scan", duration);
	}

	// Creates the target device object, registers callbacks, and starts connecting.
	private void ConnectToDevice(string address)
	{
		// Stop if the Bluetooth manager or device address is unavailable.
		if (!IsManagerAvailable || string.IsNullOrEmpty(address))
		{
			OnTargetDeviceConnectionFailed("Bluetooth manager or device address is unavailable.");
			return;
		}

		_isConnecting = true;
		SetState(GRIPConnectionState.Connecting);
		GD.Print("Attempting to connect to: " + address);

		Variant deviceVariant = _bluetoothManager.Call("connect_device", address);
		_targetDevice = deviceVariant.As<RefCounted>();

		// Stop if device object isn't provided.
		if (_targetDevice == null)
		{
			OnTargetDeviceConnectionFailed("Could not create BLE device object.");
			return;
		}

		// Handle successful and failed connection attempts.
		_targetDevice.Connect("connected", Callable.From(OnTargetDeviceConnected));
		_targetDevice.Connect("connection_failed", Callable.From<string>(OnTargetDeviceConnectionFailed));

		// Handle the service list returned after device discovery.
		_targetDevice.Connect("services_discovered", Callable.From<Godot.Collections.Array>(OnServicesDiscovered));

		// Handle bluetooth disconnection.
		_targetDevice.Connect("disconnected", Callable.From(OnTargetDeviceDisconnected));

		// Handle the result of a requested read.
		_targetDevice.Connect("characteristic_read", Callable.From<string, byte[]>(OnCharacteristicRead));

		// Handle ongoing updates after subscribing to notifications.
		_targetDevice.Connect("characteristic_notified", Callable.From<string, byte[]>(OnCharacteristicNotified));

		// Report failures during operation (reads, writes, subscriptions).
		_targetDevice.Connect("operation_failed", Callable.From<string, string>(OnOperationFailed));

		// Begin the connection attempt.
		_targetDevice.Call("connect_async");
	}

	// Checks whether the glove is currently connected.
	public bool IsConnected()
	{
		return _targetDevice != null && _targetDevice.Call("is_connected").AsBool();
	}

	// Requests ongoing updates from the glove's characteristic.
	private void SubscribeToNotifications()
	{
		if (!IsConnected()) return;
		_targetDevice.Call("subscribe_characteristic", ServiceUuid, CharacteristicUuid);
	}

	// Requests a write of the provided bytes to the glove's characteristic.
	public void SendData(byte[] data)
	{
		if (!IsConnected()) return;
		_targetDevice.Call("write_characteristic", ServiceUuid, CharacteristicUuid, data, true);
	}

	// Requests disconnection from the glove.
	public void Disconnect()
	{
		if (!IsConnected()) return;
		_targetDevice.Call("disconnect");
	}

	// Stores the adapter initialization result and reports the current connection stage.
	private void OnAdapterInitialized(bool success, string error)
	{
		_isAdapterInitialized = success;
		if (success)
		{
			GD.Print("Bluetooth initialized successfully!");
			SetState(GRIPConnectionState.Available);
		}
		else
		{
			GD.Print("Bluetooth initialization failed: " + error);
			SetState(GRIPConnectionState.Unavailable);
			OperationFailed?.Invoke("initialize", error);
		}
	}

	// Examines each discovered device and saves its address if its name matches the glove.
	private void OnDeviceDiscovered(Godot.Collections.Dictionary deviceInfo)
	{
		if (!_isScanning || !deviceInfo.ContainsKey("name") || !deviceInfo.ContainsKey("address")) return;

		if (deviceInfo["name"].AsString() == DeviceName)
		{
			_targetDeviceAddress = deviceInfo["address"].AsString();
			GD.Print("Target Device Found!");
			GD.Print("Target address: " + _targetDeviceAddress);
		}
	}

	// Handles the end of scanning. Connects if the glove is found or reports no device discovered.
	private void OnScanStopped()
	{
		if (!_isScanning) return;
		_isScanning = false;
		GD.Print("BLE scan finished.");

		if (_targetDeviceAddress != "")
		{
			ConnectToDevice(_targetDeviceAddress);
		}
		else
		{
			SetState(GRIPConnectionState.GloveNotFound);
			GD.Print("Glove not found. Check that ESP32 is properly connected and powered.");
		}
	}

	// Reports a successful glove connection to Main.
	private void OnTargetDeviceConnected()
	{
		_isConnecting = false;
		SetState(GRIPConnectionState.Connected);
		GD.Print("Successfully connected to " + DeviceName);
		Connected?.Invoke();

		GD.Print("Discovering GATT services...");

		// Request the service and characteristic available on the ESP32.
		_targetDevice.Call("discover_services");
	}

	// Reports a failed glove connection attempt to Main.
	private void OnTargetDeviceConnectionFailed(string error)
	{
		_isConnecting = false;
		SetState(GRIPConnectionState.Failed);
		ConnectionFailed?.Invoke(error);
	}

	// Called when the program finishes discovering the connected device's services. Requests a read of the characteristic's current value.
	private void OnServicesDiscovered(Godot.Collections.Array services) 
	{ 
		GD.Print("Services Discovered!"); 
		 
		// Examine each service reported.
		foreach (Variant serviceVariant in services) 
		{ 
			// Convert the GDBLE plugin's Variant into service details.
			Godot.Collections.Dictionary service = serviceVariant.AsGodotDictionary(); 
			 
			// Skips entries that don't contain a service UUID.
			if (!service.ContainsKey("uuid"))
			{
				continue;
			}
			
			string discoveredServiceUuid = service["uuid"].AsString();
			
			// Skip services that do not match the glove's service
			if (discoveredServiceUuid != ServiceUuid)
			{
				continue;
			}
			
			GD.Print("Glove service found");
			
			// Obtain characteristic list before finding and reading data.
			if (!service.ContainsKey("characteristics"))
			{
				GD.Print("No characteristic list was provided for the glove service");
				return;
			}
			
			Godot.Collections.Array characteristics = service["characteristics"].AsGodotArray();
			
			// Examine characteristics within the matching service.
			foreach (Variant characteristicVariant in characteristics)
			{
				Godot.Collections.Dictionary characteristic = characteristicVariant.AsGodotDictionary();
				
				if (!characteristic.ContainsKey("uuid"))
				{
					continue;
				}
				
				string discoveredCharacteristicUuid = characteristic["uuid"].AsString();
				
				// Skip characteristics that do not match our data characteristic.
				if (discoveredCharacteristicUuid != CharacteristicUuid)
				{
					continue;
				}
				
				GD.Print("Glove data characteristic found. Reading...");
				
				//Request current value. Result arrives through OnCharacteristicRead().
				_targetDevice.Call("read_characteristic", ServiceUuid, CharacteristicUuid);
				
				//Target found and read requested.
				return;
			}
			
			GD.Print("Glove data characteristic was not found.");
			return;
			}
			
			GD.Print("Glove service was not found.");
	}

	// Reports that the glove has disconnected.
	private void OnTargetDeviceDisconnected()
	{
		_isConnecting = false;
		SetState(GRIPConnectionState.Disconnected);
		Disconnected?.Invoke();
	}

	// Passes the requested value to the communication component, then requests ongoing updates.
	private void OnCharacteristicRead(string characteristicUuid, byte[] data)
	{
		if (characteristicUuid != CharacteristicUuid) return;
		CharacteristicRead?.Invoke(characteristicUuid, data);

		// Notification setup belongs to the Bluetooth client rather than the message parser.
		SubscribeToNotifications();
		GD.Print("Notification subscription requested");
	}

	// Passes incoming notifications to the communication component without changing the bytes.
	private void OnCharacteristicNotified(string characteristicUuid, byte[] data)
	{
		if (characteristicUuid != CharacteristicUuid) return;
		CharacteristicNotified?.Invoke(characteristicUuid, data);
	}

	// Reports operation name and error when a read, write, or subscription fails.
	private void OnOperationFailed(string operation, string error)
	{
		OperationFailed?.Invoke(operation, error);
	}

	// Stores the new connection stage and reports it to interested components.
	private void SetState(GRIPConnectionState state)
	{
		State = state;
		StateChanged?.Invoke(state);
	}
}
