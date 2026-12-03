using Godot;

// Sets up the glove components and handles the demonstration interface.
public partial class Main : Control
{
	private GRIPBluetoothClient _gripBluetoothClient; // Holds our glove Bluetooth client.
	private GRIPCommunication _gripCommunication; // Holds our glove message handling component.
	private Label _statusLabel; // Holds label that displays connection status.
	private Label _receivedDataLabel; // Holds label that displays the latest message from the glove.

	// Sets up the interface, creates the components, registers callbacks, and starts Bluetooth initialization.
	public override void _Ready()
	{
		SetupInterface();
		CreateComponents();
		RegisterCallbacks();

		// Register incoming data handling before starting Bluetooth.
		_gripCommunication.Begin();
		_gripBluetoothClient.Initialize();
		GD.Print("Test Demo Started");
	}

	// Finds interface labels and displays their starting values.
	private void SetupInterface()
	{
		_statusLabel = GetNode<Label>("Status Label");
		_receivedDataLabel = GetNode<Label>("Received Data Label");

		_statusLabel.Text = "Connection Status: Not Connected";
		_receivedDataLabel.Text = "Received Data: Waiting...";
	}

	// Creates the Bluetooth client and the communication object that uses it.
	private void CreateComponents()
	{
		_gripBluetoothClient = new GRIPBluetoothClient();
		AddChild(_gripBluetoothClient);

		_gripCommunication = new GRIPCommunication(_gripBluetoothClient);
	}

	// Registers the functions that update the interface and report errors.
	private void RegisterCallbacks()
	{
		_gripBluetoothClient.StateChanged += OnConnectionStateChanged;
		_gripBluetoothClient.ConnectionFailed += OnTargetDeviceConnectionFailed;
		_gripBluetoothClient.OperationFailed += OnOperationFailed;

		_gripCommunication.InitialMessageReceived += OnInitialMessageReceived;
		_gripCommunication.MessageReceived += OnMessageReceived;
		_gripCommunication.FlexAngleReceived += OnFlexAngleReceived;
	}

	// Called when the scan button is pressed. Requests a scan and automatic connection to the glove.
	private void OnScannerButtonPressed()
	{
		GD.Print("Scan Button Pressed");
		_gripBluetoothClient.ScanAndConnect();
	}

	// Updates interface labels when the Bluetooth client reports a connection stage.
	private void OnConnectionStateChanged(GRIPConnectionState state)
	{
		switch (state)
		{
			case GRIPConnectionState.Initializing:
				_statusLabel.Text = "Connection Status: Initializing...";
				break;
			case GRIPConnectionState.Available:
				_statusLabel.Text = "Connection Status: Not Connected";
				break;
			case GRIPConnectionState.Scanning:
				_statusLabel.Text = "Connection Status: Scanning...";
				_receivedDataLabel.Text = "Received Data: Waiting...";
				break;
			case GRIPConnectionState.Connecting:
				_statusLabel.Text = "Connection Status: Connecting...";
				break;
			case GRIPConnectionState.Connected:
				_statusLabel.Text = "Connection Status: Connected";
				break;
			case GRIPConnectionState.Disconnected:
				_statusLabel.Text = "Connection Status: Disconnected";
				_receivedDataLabel.Text = "Received Data: Disconnected";
				GD.Print("Glove Test Disconnected");
				break;
			case GRIPConnectionState.GloveNotFound:
				_statusLabel.Text = "Connection Status: Glove not found";
				break;
			case GRIPConnectionState.Unavailable:
				_statusLabel.Text = "Connection Status: Bluetooth unavailable";
				break;
			case GRIPConnectionState.Failed:
				_statusLabel.Text = "Connection Status: Connection failed";
				break;
		}
	}

	// Reports failure of a bluetooth connection attempt.
	private void OnTargetDeviceConnectionFailed(string error)
	{
		GD.Print("Connection failed: " + error);
	}

	// Displays the initial message read from the glove.
	private void OnInitialMessageReceived(string message)
	{
		GD.Print("Message from board: " + message);
	}

	// Displays the latest message received from GRIP communication.
	private void OnMessageReceived(string message)
	{
		// Replace the displayed data value with the newest incoming message.
		_receivedDataLabel.Text = "Received Data: " + message;

		// Display each incoming message as it arrives.
		GD.Print("Board update: " + message);
	}

	// Displays the current flex sensor angle received from GRIP communication.
	private void OnFlexAngleReceived(float angle)
	{
		_receivedDataLabel.Text = $"Flex Angle: {angle:F2} degrees";
	}

	// Called when disconnect button is pressed. Requests disconnection if the glove is connected.
	private void OnDisconnectButtonPressed()
	{
		if (!_gripBluetoothClient.IsConnected())
		{
			GD.Print("The glove is not currently connected.");
			return;
		}

		GD.Print("Disconnection requested.");
		_gripBluetoothClient.Disconnect();
	}

	// Reports operation name and error when a read, write, or subscription fails.
	private void OnOperationFailed(string operation, string error)
	{
		GD.Print("BLE Operation Failed " + operation + " | " + error);
	}

	// Removes callbacks when Main leaves the scene tree.
	public override void _ExitTree()
	{
		if (_gripCommunication != null)
		{
			_gripCommunication.End();
			_gripCommunication.InitialMessageReceived -= OnInitialMessageReceived;
			_gripCommunication.MessageReceived -= OnMessageReceived;
			_gripCommunication.FlexAngleReceived -= OnFlexAngleReceived;
		}

		if (_gripBluetoothClient != null)
		{
			_gripBluetoothClient.StateChanged -= OnConnectionStateChanged;
			_gripBluetoothClient.ConnectionFailed -= OnTargetDeviceConnectionFailed;
			_gripBluetoothClient.OperationFailed -= OnOperationFailed;
		}
	}
}
