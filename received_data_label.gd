extends Label

## Root Node3D scene containing the finger handlers and $Hand.
@export var root_scene_path: NodePath = NodePath("../..")

## Which finger slot to update (0: Thumb, 1: Index, 2: Middle, 3: Ring, 4: Little).
@export_range(0, 4, 1) var finger_index: int = 1

## If true, sends the converted int to all 5 finger inputs instead of just finger_index.
@export var apply_to_all_fingers: bool = false

@export_group("Degree to Int Mapping")
@export var min_degrees: float = 0.0
@export var max_degrees: float = 90.0
## Defaults to 0..1023 to match the 1023 scale used in your root script.
@export var min_int_value: int = 0
@export var max_int_value: int = 1023

var _last_seen_text: String = ""
var _root_node: Node = null
var _regex := RegEx.new()


func _ready() -> void:
	_regex.compile("(-?\\d+(?:\\.\\d+)?)")
	if not root_scene_path.is_empty():
		_root_node = get_node_or_null(root_scene_path)


func _process(_delta: float) -> void:
	if text == _last_seen_text:
		return
	_last_seen_text = text

	# Only react to flex angle updates written by Main.cs
	if not text.begins_with("Flex Angle:"):
		return

	var degrees := _extract_degrees(text)
	if is_nan(degrees):
		return

	var transformed_value: int = _degrees_to_int(degrees)
	_send_to_root(transformed_value)


func _extract_degrees(raw_text: String) -> float:
	var match := _regex.search(raw_text)
	if match == null:
		return NAN
	return match.get_string().to_float()


func _degrees_to_int(degrees: float) -> int:
	if is_equal_approx(max_degrees, min_degrees):
		return clampi(min_int_value, mini(min_int_value, max_int_value), maxi(min_int_value, max_int_value))

	var mapped := remap(degrees, min_degrees, max_degrees, float(min_int_value), float(max_int_value))
	var low := mini(min_int_value, max_int_value)
	var high := maxi(min_int_value, max_int_value)
	return clampi(int(round(mapped)), low, high)


func _send_to_root(value: int) -> void:
	if _root_node == null and not root_scene_path.is_empty():
		_root_node = get_node_or_null(root_scene_path)
	if _root_node == null:
		push_warning("FlexAngleRelay: Could not find root_scene_path.")
		return

	var float_val := float(value)
	if apply_to_all_fingers:
		for i in range(4):
			_call_finger_handler(i+1, float_val)
	else:
		_call_finger_handler(finger_index, float_val)


func _call_finger_handler(index: int, value: float) -> void:
	match index:
		0:
			if _root_node.has_method("_on_thumb_value_changed"):
				_root_node._on_thumb_value_changed(value)
		1:
			if _root_node.has_method("_on_index_value_changed"):
				_root_node._on_index_value_changed(value)
		2:
			if _root_node.has_method("_on_middle_value_changed"):
				_root_node._on_middle_value_changed(value)
		3:
			if _root_node.has_method("_on_ring_value_changed"):
				_root_node._on_ring_value_changed(value)
		4:
			if _root_node.has_method("_on_little_value_changed"):
				_root_node._on_little_value_changed(value)
