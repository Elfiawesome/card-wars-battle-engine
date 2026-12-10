extends MarginContainer
# Fire and forget!

@onready var background_control: Control = $Control
@onready var top_bar: ColorRect = $Control/TopBar
@onready var left: ColorRect = $Control/Left
@onready var right: ColorRect = $Control/Right
@onready var content_container: MarginContainer = $MarginContainer

func _ready() -> void:
	content_container.modulate.a = 0.0;
	var tween := create_tween()
	tween.set_parallel(true)\
		.set_ease(Tween.EASE_IN_OUT)\
		.set_trans(Tween.TRANS_CIRC)
	tween.tween_property(top_bar, "custom_minimum_size:x", size.x, 1.0)
	tween.tween_property(left, "custom_minimum_size:x", size.x / 2, 1.0)
	tween.tween_property(right, "custom_minimum_size:x", size.x / 2, 1.0)
	tween.tween_property(content_container, "modulate:a", 1.0, 1.0)
	tween.chain()
	
	tween.tween_property(top_bar, "custom_minimum_size:x", 0.0, 1.0)
	tween.tween_property(left, "custom_minimum_size:x", 0.0, 1.0)
	tween.tween_property(right, "custom_minimum_size:x", 0.0, 1.0)
	tween.tween_property(content_container, "modulate:a", 0.0, 1.0)
	tween.chain()
	
	tween.tween_callback(
		func() -> void:
			queue_free()
	)

func set_data(data: Dictionary) -> void:
	if data.has("background_color"): 
		var color: Color = data.get("background_color")
		var shader : ShaderMaterial = $Control.material
		shader.set_shader_parameter("tint", color)
		$Control/TopBar.color = color
		$Control/TopBar.color.a = 1
	
	if data.has("main"): $MarginContainer/VBoxContainer/Main.text = data.get("main")
	if data.has("sub"): $MarginContainer/VBoxContainer/Sub.text = data.get("sub")
