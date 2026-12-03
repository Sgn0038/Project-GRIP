extends Control

const SERVICE_UUID := "4faac1ea-1841-4c5a-a838-a384a8c4d357"
const CHARACTERISTIC_UUID := "beb5483e-36e1-4688-b7f5-ea07361b26a8"
const DEVICE_NAME := "Haptic_Glove_ESP32"

var _bluetooth_manager: Node = null
var _target_device: RefCounted = null
var _target_device_address := ""

@onready var _status_label: Label = $"Status Label"
@onready var _received_data_label: Label = $"Received Data Label"


func _ready() -> void:
	_status_label.text = "Connection Status: Not Connected"
	_received_data_label.text = "Received Data: Waiting..."

	print("Test Demo Started")

	if not ClassDB.class_exists("BluetoothManager"):
		_status_label.text = "Connection Status: Bluetooth unavailable"
		print("BluetoothManager is unavailable.")
		return

	var manager_variant: Variant = ClassDB.instantiate("BluetoothManager")
	_bluetooth_manager = manager_variant as Node
	if _bluetooth_manager == null:
		print("Failed to instantiate BluetoothManager.")
		return

	add_child(_bluetooth_manager)

	_bluetooth_manager.adapter_initialized.connect(_on_adapter_initialized)
	_bluetooth_manager.device_discovered.connect(_on_device_discovered)
	_bluetooth_manager.scan_stopped.connect(_on_scan_stopped)

	_bluetooth_manager.initialize()


func _on_adapter_initialized(success: bool, error: String) -> void:
	if success:
		print("Bluetooth initialized successfully!")
	else:
		print("Bluetooth initialization failed: " + error)


func on_scanner_button_pressed() -> void:
	print("Scan Button Pressed")

	if _bluetooth_manager == null:
		print("BluetoothManager is not available.")
		return

	_target_device_address = ""
	print("Starting BLE scan...")

	_status_label.text = "Connection Status: Scanning..."
	_bluetooth_manager.start_scan(10.0)


func _on_device_discovered(device_info: Dictionary) -> void:
	if device_info.has("name"):
		var device_name: String = str(device_info["name"])
		if device_name == DEVICE_NAME:
			print("Target Device Found!")
			if device_info.has("address"):
				_target_device_address = str(device_info["address"])
				print("Target address: " + _target_device_address)


func _on_scan_stopped() -> void:
	print("BLE scan finished.")

	# Optional debug listing of all discovered devices:
	# var devices = _bluetooth_manager.get_discovered_devices()
	# print("List of discovered devices:")
	# print(devices)

	if not _target_device_address.is_empty():
		_connect_to_target_device()
	else:
		print("Glove not found. Check that ESP32 is properly connected and powered.")


func _connect_to_target_device() -> void:
	if _target_device_address.is_empty():
		print("No target device address is available.")
		return

	print("Attempting to connect to: " + _target_device_address)
	_status_label.text = "Connection Status: Connecting..."

	var device_variant: Variant = _bluetooth_manager.connect_device(_target_device_address)
	_target_device = device_variant as RefCounted

	if _target_device == null:
		print("Could not create BLE device object.")
		return

	_target_device.connected.connect(_on_target_device_connected)
	_target_device.services_discovered.connect(_on_services_discovered)
	_target_device.disconnected.connect(_on_target_device_disconnected)
	_target_device.connection_failed.connect(_on_target_device_connection_failed)
	_target_device.characteristic_read.connect(_on_characteristic_read)
	_target_device.characteristic_notified.connect(_on_characteristic_notified)
	_target_device.operation_failed.connect(_on_operation_failed)

	_target_device.connect_async()


func _on_target_device_connected() -> void:
	_status_label.text = "Connection Status: Connected"
	print("Successfully connected to " + DEVICE_NAME)
	print("Discovering GATT services...")
	_target_device.discover_services()


func _on_target_device_connection_failed(error: String) -> void:
	print("Connection failed: " + error)


func _on_services_discovered(services: Array) -> void:
	print("Services Discovered!")

	for service_variant in services:
		if not (service_variant is Dictionary):
			continue
		var service: Dictionary = service_variant

		if not service.has("uuid"):
			continue

		var discovered_service_uuid: String = str(service["uuid"])
		if discovered_service_uuid != SERVICE_UUID:
			continue

		print("Glove service found")

		if not service.has("characteristics"):
			print("No characteristic list was provided for the glove service")
			return

		var characteristics_variant: Variant = service["characteristics"]
		if not (characteristics_variant is Array):
			print("Characteristics list is not an Array.")
			return
		var characteristics: Array = characteristics_variant

		for characteristic_variant in characteristics:
			if not (characteristic_variant is Dictionary):
				continue
			var characteristic: Dictionary = characteristic_variant

			if not characteristic.has("uuid"):
				continue

			var discovered_characteristic_uuid: String = str(characteristic["uuid"])
			if discovered_characteristic_uuid != CHARACTERISTIC_UUID:
				continue

			print("Glove data characteristic found. Reading...")
			_target_device.read_characteristic(SERVICE_UUID, CHARACTERISTIC_UUID)
			return

		print("Glove data characteristic was not found.")
		return

	print("Glove service was not found.")


func _on_characteristic_read(characteristic_uuid: String, data: PackedByteArray) -> void:
	var message: String = data.get_string_from_utf8()
	print("Message from board: " + message)

	_send_test_message()

	_target_device.subscribe_characteristic(SERVICE_UUID, CHARACTERISTIC_UUID)
	print("Notification subscription requested")


func _on_characteristic_notified(characteristic_uuid: String, data: PackedByteArray) -> void:
	if characteristic_uuid != CHARACTERISTIC_UUID:
		return

	var message: String = data.get_string_from_utf8()
	_received_data_label.text = "Received Data: " + message
	print("Board update: " + message)


func _send_test_message() -> void:
	var data: PackedByteArray = "Hello, from Godot!".to_utf8_buffer()
	_target_device.write_characteristic(SERVICE_UUID, CHARACTERISTIC_UUID, data, true)
	print("Test message write requested.")


func on_disconnect_button_pressed() -> void:
	if _target_device == null:
		print("No device is available to disconnect.")
		return

	#if not _target_device.is_connected():
		#print("The glove is not currently connected.")
		#return

	print("Disconnection requested.")
	#_target_device.disconnect()


func _on_target_device_disconnected() -> void:
	_status_label.text = "Connection Status: Disconnected"
	_received_data_label.text = "Received Data: Disconnected"
	print("Glove Test Disconnected")


func _on_operation_failed(operation: String, error: String) -> void:
	print("BLE Operation Failed " + operation + " | " + error)
