extends  Node

# === Signals === (snake_case)
signal game_over(won : bool)
signal round_won()


# === Enums === (PascalCase, members CONSTANT_CASE)

# === Constants === (CONSTANT_CASE)

# === Exported Vars === (snake_case)
@export var sequence_len_by_level = [1, 2, 2, 5, 5, 8]
@export var win_amt = .1;
@export var loss_amt = .05;
@export var progress_update_time = .25;
@export var symbols : Array[Texture2D] = []
@export var colors : Array[Color] = []
@export_enum("RANDOM", "BAGGED", "VARY_ONE" ) var _pick_type : int
@export var bag_min_size = 8; # if bag has less than this in it left, it will reset
@export var vary_one_allow_repeats = true;
@export var input_wrong_shake_time = .45;
@export var input_wrong_shake_amount = 50;
@export var input_freeze_time = .3;

# === Public Vars === (snake_case)

var current_sequence : Array[Array] = [] # sub arrays are symbol (texture), color, done (bool)

# === Private Vars === (_underscored_snake_case)
@onready var _progress_cont = $ProgressContainer
@onready var _progress_disp = $ProgressContainer/ProgressDisplay
@onready var _progress_lead = $ProgressContainer/ProgressChangeDisplay
@onready var _input = $InputVP/BossInput
@onready var _display = $DisplayVP/BossDisplay
@onready var _input_timer = $InputTimer
@onready var _input_timer_disp = $ProgressContainer/InputTimeContainer/InputTimeBar
@onready var _color_symbol_bag : Array = []
@onready var sound_controller : SoundController = $SoundController
@onready var _warning : Control = $WarningLayer/WarningSprite
var _curr_lvl = 0
var _progress = 0;
var _progress_anim : Tween;
var _timer_anim : Tween;
var _footsteps_tween : Tween
# === Godot Methods ===

func  _ready() -> void:
	_input.make_folders(symbols, colors)
	_input.connect("selected", handle_player_input)
	_input_timer.connect("timeout", func():
		start_round(_curr_lvl - 1)
		set_progress(_progress - loss_amt)
		sound_controller.play_sound(SoundController.SoundNames.BOS_SEQUENCE_FAIL))
	pass

# === Further Methods === (public snake_case, private _underscored_snake_case, local vars snake_case)

## starts a new round (each sequence) of the game at the given difficulty level
func start_round(lvl : int):
	if lvl == 0:
		_progress_cont.show()
	# fix level to be in bounds
	lvl = clampi(lvl, 0, len(sequence_len_by_level)-1)
	_curr_lvl = lvl
	
	create_new_sequence(sequence_len_by_level[lvl])
	_display.display_symbols(current_sequence)
	_input_timer.start()
	if is_instance_valid(_timer_anim) and _timer_anim.is_running():
		_timer_anim.kill();
	_timer_anim = create_tween()
	_timer_anim.tween_property(_input_timer_disp, "value", 0, _input_timer.wait_time).from(1)

func stop_game(gameWon : bool, emit = true):
	_progress_cont.hide()
	_display.clear_symbols() # clear visuals
	current_sequence.clear() # clear internal
	_input_timer.stop() # stop input timer
	_progress = 0;
	_progress_disp.value = 0;
	_progress_lead.value = 0;
	# kill anims
	if is_instance_valid(_timer_anim) and _timer_anim.is_running(): 
		_timer_anim.kill();
	# close
	
	if(emit):
		emit_signal("game_over", gameWon)
	

func handle_player_input(sym_i : int, col_i : int):
	var tex = symbols[sym_i]
	var col = colors[col_i]
	var submit_index =  try_submit_pair(tex, col)
	if submit_index != -1:
		_display.mark_symbol_complete(submit_index)
		if is_sequence_complete(current_sequence):
			emit_signal("round_won")
			set_progress( _progress + win_amt)
			if( _progress < 1):
				start_round(_curr_lvl + 1)
			else:
				emit_signal("game_over", true)
	else: 
		_input.freeze_input(input_wrong_shake_time, input_wrong_shake_amount, input_freeze_time)
		pass
	pass


func create_new_sequence(length : int) -> void:
	current_sequence.clear()
	
	for i in range(length):
		var new_pair = (
			_get_symbol_color_pair(current_sequence[i-1]) 
			if len(current_sequence) >= 1 else 
			_get_symbol_color_pair() )
		# mark uncompleted and add to seq
		new_pair.append(false)
		current_sequence.append(new_pair) 


## returns if the the sequence passed is complete (if for all subarrays the third element is not false)
## this means that empty seq are true, as 0 subarrays have a not-false 3rd element
## if any subarray does not have a third element (len < 3) returns false 
func is_sequence_complete(seq : Array[Array]) -> bool:
	for subarray_i in range(len(seq)):
		if len(seq[subarray_i]) < 3:
			return false
		if seq[subarray_i][2] == false:
			return false
	sound_controller.play_sound(SoundController.SoundNames.BOS_SEQUENCE_FINISH)
	return true 

func try_submit_pair(sym : Texture2D, col : Color) -> int:
	# find first false entry
	var i = current_sequence.find_custom(func(pair): return !pair[2] and pair_match(pair, [sym, col]))
	if i == -1:
		return -1
	current_sequence[i][2] = true
	return i

func _get_symbol_color_pair(prev : Array = []) -> Array: # Symbol, Color
	var tex : Texture2D;
	var col : Color;
	match _pick_type:
		2:
			# if we can't do this, fallback to random
			if (not prev) or len(prev) < 2:
				tex = symbols.pick_random()
				col = colors.pick_random()
			elif vary_one_allow_repeats:
				if randf() > .5:
					# change color
					tex = prev[0]
					col = colors.pick_random()
				else :
					# change symbol
					tex = symbols.pick_random()
					col = prev[1]
			else:
				var options = _color_symbol_bag.filter(func(pair):
						return pair_match(pair, prev, false))
				if len(options) == 0:
					fill_bag()
					options = _color_symbol_bag.filter(func(pair):
						return pair_match(pair, prev, false))
					if len(options) == 0:
						push_error("bag fill did not fix no matching option")
						return [] #should be unreachable..
				var pick = options.pick_random()
				_color_symbol_bag.remove_at(_color_symbol_bag.find(pick))
				tex = pick[0]
				col = pick[1]
		1:
			if len(_color_symbol_bag) < max(bag_min_size, 1):
				fill_bag()
			var pick_i = randi_range(0, len(_color_symbol_bag)-1)
			tex = _color_symbol_bag[pick_i][0]
			col = _color_symbol_bag[pick_i][1]
			_color_symbol_bag.remove_at(pick_i)
		0, _:
			tex = symbols.pick_random()
			col = colors.pick_random()
	return [tex, col]

func pair_match(a : Array, b : Array, strict : bool = true) -> bool:
	if strict:
		return (a[0] == b[0]) and (a[1] == b[1])
	else:
		return (a[0] == b[0]) or (a[1] == b[1])

func fill_bag():
	_color_symbol_bag.clear()
	for sym_i in len(symbols):
		for col_i in len(colors):
			_color_symbol_bag.append([symbols[sym_i], colors[col_i]])
	_color_symbol_bag.shuffle()

func set_progress(new : float):
	if _progress == new: return;
	var more = new > _progress
	_progress = new
	_progress_disp.self_modulate = _progress_disp.get_theme_color("success_tint") if more else _progress_disp.get_theme_color("fail_tint")
	_progress_lead.value = new
	
	if is_instance_valid(_progress_anim) and _progress_anim.is_running():
		_progress_anim.kill()
	
	_progress_anim = create_tween()
	_progress_anim.tween_property(_progress_disp, "value", _progress, progress_update_time)
	_progress_anim.tween_property(_progress_disp, "self_modulate", Color(1,1,1,1), progress_update_time)

func set_arrival_stage(stage: int, time_left: float = 0.0) -> void:
	var footsteps : AudioStreamPlayer3D = sound_controller.sound_players[SoundController.SoundNames.BOS_FOOTSTEPS]
	match stage:
		0:
			if is_instance_valid(_footsteps_tween) and _footsteps_tween.is_running():
				_footsteps_tween.kill()
			sound_controller.fade_stop(SoundController.SoundNames.BGM)
			sound_controller.fade_stop(SoundController.SoundNames.BOS_BGM_KEYS)
			sound_controller.stop_sound(SoundController.SoundNames.BOS_FOOTSTEPS)
			_warning.visible = false
		1:
			sound_controller.play_sound(SoundController.SoundNames.BGM)
			sound_controller.play_sound(SoundController.SoundNames.BOS_BGM_KEYS)
		2:
			_footsteps_tween = _ramp_volume(footsteps, -20, 0, time_left)
			sound_controller.play_sound(SoundController.SoundNames.BOS_FOOTSTEPS)
			_warning.visible = true
		3:
			if is_instance_valid(_footsteps_tween) and _footsteps_tween.is_running():
				_footsteps_tween.kill()
			sound_controller.stop_sound(SoundController.SoundNames.BOS_FOOTSTEPS)
			sound_controller.adjust_volume(SoundController.SoundNames.BGM, -13)
			sound_controller.adjust_volume(SoundController.SoundNames.BOS_BGM_KEYS, -13)
			sound_controller.change_clip(SoundController.SoundNames.BGM, "BGM")
			sound_controller.change_clip(SoundController.SoundNames.BOS_BGM_KEYS, "BGM")
			_warning.visible = false

func _ramp_volume(player : AudioStreamPlayer3D, from_db : float, to_db : float, duration : float) -> Tween:
	player.volume_db = from_db
	var t := create_tween()
	t.tween_property(player, "volume_db", to_db, maxf(duration, 0.01))
	return t
