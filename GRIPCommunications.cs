using Godot;
using System;
using System.Text;
using System.Globalization;

// Formats outgoing GRIP messages and handles incoming data. Uses GRIPBluetoothClient to transfer bytes over BLE.
public class GRIPCommunication
{
	// References the Bluetooth client used to send and receive data.
	private readonly GRIPBluetoothClient _bluetoothClient;

	// Keeps track of whether incoming data handling is registered.
	private bool _isStarted;

	// Reports the initial message read from the glove.
	public event Action<string> InitialMessageReceived;

	// Reports ongoing messages received from the glove.
	public event Action<string> MessageReceived;

	// Reports the current flex sensor angle in degrees.
	public event Action<float> FlexAngleReceived;

	// Create the communication object using an existing Bluetooth client.
	public GRIPCommunication(GRIPBluetoothClient bluetoothClient)
	{
		_bluetoothClient = bluetoothClient;
	}

	// Register the functions that handle incoming Bluetooth data. Call this before starting the Bluetooth client.
	public void Begin()
	{
		// Stop if incoming data handling is already registered.
		if (_isStarted) return;

		_bluetoothClient.CharacteristicRead += OnCharacteristicRead;
		_bluetoothClient.CharacteristicNotified += OnCharacteristicNotified;
		_isStarted = true;
	}

	// Remove incoming data handling when the communication object is no longer needed.
	public void End()
	{
		if (!_isStarted) return;

		_bluetoothClient.CharacteristicRead -= OnCharacteristicRead;
		_bluetoothClient.CharacteristicNotified -= OnCharacteristicNotified;
		_isStarted = false;
	}

	// Converts a text message into bytes and requests a write to the glove's characteristic.
	public void SendMessage(string message)
	{
		// Convert the message into bytes for Bluetooth transmission.
		byte[] data = Encoding.UTF8.GetBytes(message);

		// Write to the ESP32 characteristic and request acknowledgement.
		_bluetoothClient.SendData(data);
	}

	// Converts test greeting into bytes and requests a write to the gloves characteristic.
	public void SendTestMessage()
	{
		if (!_bluetoothClient.IsConnected()) return;

		SendMessage("Hello, from Godot!");
		GD.Print("Test message write requested.");
	}

	// Handles the initial characteristic read and sends the test greeting.
	private void OnCharacteristicRead(string characteristicUuid, byte[] data)
	{
		// Convert received bytes into readable data.
		string message = Encoding.UTF8.GetString(data);
		InitialMessageReceived?.Invoke(message);
		ParseFlexMessage(message);

		SendTestMessage();

	}

	// Converts incoming notification bytes into text and passes the message to Main.
	private void OnCharacteristicNotified(string characteristicUuid, byte[] data)
	{
		// Convert incoming updates from bytes to text
		string message = Encoding.UTF8.GetString(data);
		MessageReceived?.Invoke(message);
		ParseFlexMessage(message);
	}

	// Extracts the flex angle from a received FLEX message.
	private void ParseFlexMessage(string message)
	{
		// Separate the message identifier from the sensor value.
		string[] values = message.Split(',');
		if (values.Length != 2 || values[0] != "FLEX") return;

		// Convert the angle using the decimal format sent by the ESP32.
		if (!float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float angle) ||
			float.IsNaN(angle) || float.IsInfinity(angle) || angle < 0.0f || angle > 90.0f)
		{
			GD.Print("Invalid flex sensor message: " + message);
			return;
		}

		// Pass the numerical angle to interested components.
		FlexAngleReceived?.Invoke(angle);
	}
}
