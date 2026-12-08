class_name SoundController
extends  Node

# === Constants === (CONSTANT_CASE)

enum SoundNames {
	BGM,
	WON,
	LOST,
	SNK_TURNED_LEFT,
	SNK_TURNED_RIGHT,
	SNK_HURT_A,
	SNK_HURT_B,
	SNK_EAT_PLAYER,
	SNK_EAT_APPLE,
	BOS_VIRUS_SWAT,
	BOS_SEQUENCE_FAIL,
	BOS_SEQUENCE_FINISH,
	BOS_VIRUS_APPEAR,
	BOS_VIRUS_JUMP,
	BOS_BGM_KEYS,
	BOS_FOOTSTEPS,
	VIR_MINIGAME_CONFIRM,
	VIR_MINIGAME_START
}

# === Exported Vars === (snake_case)
@export var sound_players : Dictionary[SoundNames, Node] = {}
# === Public Vars === (snake_case)

# === Private Vars === (_underscored_snake_case)

# === Godot Methods ===
func _ready():
	for player in sound_players.values():
		if (player is not AudioStreamPlayer  &&
			player is not AudioStreamPlayer2D &&
			player is not AudioStreamPlayer3D):
				push_error("Nope ", player.Name)
		pass
	pass

# === Further Methods === (public snake_case, private _underscored_snake_case, local vars snake_case)
func play_sound(sound_name : SoundNames):
	if sound_players.has(sound_name):
		sound_players[sound_name].play();
	else: 
		push_warning("requested sound ", str(SoundNames.keys()[sound_name]), " but did not have that as key in sound_player dictionary ", sound_players)

func stop_sound(sound_name : SoundNames):
	if sound_players.has(sound_name):
		sound_players[sound_name].stop();
	else: 
		push_warning("requested sound ", str(SoundNames.keys()[sound_name]), " but did not have that as key in sound_player dictionary ", sound_players)
	
func adjust_volume(sound_name : SoundNames, new_vol : float = 0):
	if sound_players.has(sound_name):
		sound_players[sound_name].volume_db = new_vol
	else: 
		push_warning("requested sound ", str(SoundNames.keys()[sound_name]), " but did not have that as key in sound_player dictionary ", sound_players)
	pass
		
func change_clip(sound_name : SoundNames, clip_name : String):
	if sound_players.has(sound_name):
		var clip_player = sound_players[sound_name]
		if clip_player.stream is AudioStreamInteractive:
			if clip_player.get_stream_playback() == null or clip_player.playing == false:
				clip_player.play()
			clip_player.get_stream_playback().switch_to_clip_by_name(clip_name)
			pass
	else:
		push_warning("requested sound clip change ", str(SoundNames.keys()[sound_name]), " but did not have that as key in sound_player dictionary ", sound_players, " or sound is not an interactive clip")
	
func fade_stop(sound_name : SoundNames, duration : float = 4):
	if sound_players.has(sound_name):
		var start_volume = sound_players[sound_name].volume_db
		
		var fade_tween = create_tween()
		fade_tween.tween_property(sound_players[sound_name], "volume_db", -80.0, duration)
		fade_tween.set_trans(Tween.TRANS_SINE)
		fade_tween.set_ease(Tween.EASE_IN)
		
		await fade_tween.finished
		sound_players[sound_name].stop();
		sound_players[sound_name].volume_db = start_volume
	else:
		push_warning("requested sound ", str(SoundNames.keys()[sound_name]), " but did not have that as key in sound_player dictionary ", sound_players)

func bus_fade(index: int, target_db : float = -25, duration : float = 2):
	var current_linear = db_to_linear(AudioServer.get_bus_volume_db(index))
	var target_linear = db_to_linear(target_db)
	
	var fade_tween = create_tween()
	fade_tween.tween_method(
		func(val: float): AudioServer.set_bus_volume_db(index, linear_to_db(val)),
		current_linear,
		target_linear,
		duration)
		
	await fade_tween.finished
	pass
