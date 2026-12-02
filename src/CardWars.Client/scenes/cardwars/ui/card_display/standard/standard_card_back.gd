# HI THIS IS A TOOL AND IS NOT MEANT TO BE USED IN THE GAME. 
# ITS JUST TEMPRORARY TO CREATE SPRITES :)
@tool
extends Control

enum CARD_TYPE { SPELL, UNIT, HERO }

@onready var top_rect: ColorRect = $SubViewport/Control/VBoxContainer/Top
@onready var bot_rect: ColorRect = $SubViewport/Control/Bot
@onready var title_label: Label = $SubViewport/Control/MarginContainer/MarginContainer/VBoxContainer/Title
@onready var sub_title_label: Label = $SubViewport/Control/MarginContainer/MarginContainer/VBoxContainer/SubTitle

@export var card_type: CARD_TYPE = CARD_TYPE.UNIT:
	set(value):
		card_type = value
		match (card_type):
			CARD_TYPE.UNIT:
				title_label.text = "UNIT"
				top_rect.color = Color("2979ff")
			CARD_TYPE.SPELL:
				title_label.text = "SPELL"
				top_rect.color = Color("64f03a")
			CARD_TYPE.HERO:
				title_label.text = "HERO"
				top_rect.color = Color("ff2929")
		
		bot_rect.color = top_rect.color
		bot_rect.color.v -= (100.0 - 64.0) / 100.0
	get():
		return card_type

func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and event.keycode == KEY_Q:
		_render_all()

func _render_all() -> void:
	card_type = CARD_TYPE.UNIT
	await render("unit")

	card_type = CARD_TYPE.SPELL
	await render("spell")

	card_type = CARD_TYPE.HERO
	await render("hero")

func render(file_name: String = "") -> void:
	await RenderingServer.frame_post_draw
	var image: Image = $SubViewport.get_texture().get_image()
	image.save_png("res://" + file_name + ".png")
