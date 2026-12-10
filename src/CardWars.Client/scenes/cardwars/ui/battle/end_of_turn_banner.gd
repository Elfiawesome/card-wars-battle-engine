extends MarginContainer
# Fire and forget!
@onready var left: ColorRect = $Control/Left
@onready var right: ColorRect = $Control/Right
@onready var content_container: MarginContainer = $MarginContainer

func _ready() -> void:
	content_container.modulate.a = 0.0;
	var tween := create_tween()
	tween.set_parallel(true)\
		.set_ease(Tween.EASE_IN_OUT)\
		.set_trans(Tween.TRANS_CIRC)
	tween.tween_property(left, "custom_minimum_size:x", size.x / 2, 1.0)
	tween.tween_property(right, "custom_minimum_size:x", size.x / 2, 1.0)
	tween.tween_property(content_container, "modulate:a", 1.0, 1.0)
	tween.chain()
	
	tween.tween_property(left, "custom_minimum_size:x", 0.0, 1.0)
	tween.tween_property(right, "custom_minimum_size:x", 0.0, 1.0)
	tween.tween_property(content_container, "modulate:a", 0.0, 1.0)
	tween.chain()
	
	tween.tween_callback(
		func() -> void:
			queue_free()
			print("Done!")
	)

func set_data(data: Dictionary) -> void:
	$MarginContainer/VBoxContainer/Main.text = data.get("main", "ERROR")
	$MarginContainer/VBoxContainer/Sub.text = data.get("sub", "ERROR")
