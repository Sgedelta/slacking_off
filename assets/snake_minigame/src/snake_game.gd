extends Node2D

# === Signals === (snake_case)
signal game_over(won : bool)

# === Enums === (PascalCase, members CONSTANT_CASE)

# === Constants === (CONSTANT_CASE)
const SPAWN_MARGIN := 4
const SNAKE = 0
const SMART_CONE_DEPTH := 3
const DUMB_CONE_DEPTH := 2
const START_BODY: Array[Vector2i] = [
				Vector2i(18,10), 
				Vector2i(20-3,10), Vector2i(19-3,10), Vector2i(18-3,10), 
				Vector2i(20-6,10), Vector2i(19-6,10), Vector2i(18-6,10), 
				Vector2i(20-9,10), Vector2i(19-9,10), Vector2i(18-9,10), 
				Vector2i(20-12,10), Vector2i(19-12,10), Vector2i(18-12,10),
				Vector2i(20-15,10), Vector2i(19-15,10), Vector2i(18-15,10), 
				]
const SNAKE_DIR = Vector2i(1, 0)
# === Exported Vars === (snake_case)
@export var snake_spawn_area := Vector4i()
@export var snake_length := 16
# === Public Vars === (snake_case)
@onready var grid: TileMapLayer = $Grid
@onready var player: Node2D = $Player
@onready var tick: Timer = $SnakeTick
@onready var snake_cone_step = Vector2i(1,1)
@onready var sound_controller : SoundController = $SoundController
var grid_size: Vector2i
var snake_body: Array[Vector2i] #= [Vector2i(5,10),Vector2i(4,10),Vector2i(3,10),Vector2i(2,10), Vector2i(1,10)]
var snake_direction = Vector2i(1,0)
# === Private Vars === (_underscored_snake_case)
# === Godot Methods ===
func  _ready() -> void:
	grid_size = $Grid.grid_size
	var tile := Vector2($Grid.tile_set.tile_size)
	var view := get_viewport_rect().size
	var s := minf(view.x / (grid_size.x * tile.x), view.y / (grid_size.y * tile.y))
	scale = Vector2(s, s)
	position = (view - Vector2(grid_size) * tile * s) * 0.5
	_reset_snake_state()
	_scatter_apples()
	sound_controller.play_sound(SoundController.SoundNames.VIR_MINIGAME_START)
	await sound_controller.sound_players[SoundController.SoundNames.VIR_MINIGAME_START].finished
	sound_controller.play_sound(SoundController.SoundNames.BGM)

func _on_snake_tick_timeout() -> void:
	var old_dir = snake_direction
	snake_direction = _find_direction()
	move_snake()
	draw_snake()
	if old_dir != snake_direction:
		var turn_noise = [SoundController.SoundNames.SNK_TURNED_LEFT, SoundController.SoundNames.SNK_TURNED_RIGHT]
		var random_turn = turn_noise.pick_random()
		sound_controller.play_sound(random_turn)
	
	if _player_lose():
		sound_controller.stop_sound(SoundController.SoundNames.BGM)
		sound_controller.play_sound(SoundController.SoundNames.SNK_EAT_PLAYER)
		show_win(false)
	elif _snake_lose():
		sound_controller.stop_sound(SoundController.SoundNames.BGM)
		sound_controller.play_sound(SoundController.SoundNames.SNK_HURT_A)
		show_win(true)

# === Further Methods === (public snake_case, private _underscored_snake_case, local vars snake_case)
func _scatter_apples() -> void:
	$Apples.scatter(grid_size, snake_body + [player.apple_tile])
	
func _reset_snake_state() -> void:
	snake_body = _generate_snake(snake_length, [player.start_tile])
	snake_direction = _pick_start_direction()

func _pick_start_direction() -> Vector2i:
	var head := snake_body[0]
	var behind := head - snake_body[1]
	var best := -behind
	var best_score := -1
	var candidates: Array[Vector2i] = [-behind, Vector2i(-behind.y, behind.x), Vector2i(behind.y, -behind.x)]
	for dir in candidates:
		var score := 0
		for i in range(1, 4):
			var cell := head + dir * i
			if _is_wall(cell) or cell in snake_body:
				break
			score += 1
		if score > best_score:
			best_score = score
			best = dir
	return best

func _generate_snake(length: int, avoid: Array) -> Array[Vector2i]:
	# keep farther from walls
	var head := Vector2i(
		randi_range(snake_spawn_area[0], snake_spawn_area[1]),
		randi_range(snake_spawn_area[2], snake_spawn_area[3]))
	var path: Array[Vector2i] = [head]
	if _extend_path(path, length, avoid, Vector2i.LEFT):
		return path
	return START_BODY.duplicate()  # fallback

func _extend_path(path: Array[Vector2i], length: int, avoid: Array, last_dir: Vector2i) -> bool:
	#backtrack recursion
	if path.size() == length:
		return true
	var dirs: Array[Vector2i] = [Vector2i.UP, Vector2i.DOWN, Vector2i.LEFT, Vector2i.RIGHT]
	dirs.append_array([last_dir, last_dir])  # weight going straight
	dirs.shuffle()
	for d in dirs:
		var cell: Vector2i = path.back() + d
		if _is_wall(cell) or cell in path or cell in avoid:
			continue
		path.append(cell)
		if _extend_path(path, length, avoid, d):
			return true
		path.pop_back()
	return false

func _find_direction() -> Vector2i:
	var left := Vector2i(snake_direction.y, -snake_direction.x)
	var goal_unclamped = player.apple_tile - snake_body[0]
	var g_max = goal_unclamped * (Vector2i.RIGHT if goal_unclamped.abs().max_axis_index() == 0 else Vector2i.DOWN)
	var g_min = goal_unclamped * (Vector2i.RIGHT if goal_unclamped.abs().min_axis_index() == 0 else Vector2i.DOWN)
	var dumb_paths: Array[Vector2i] = [g_max.clampi(-1,1), g_min.clampi(-1, 1)] 
	var smart_paths: Array[Vector2i] = [snake_direction, left, -left]
	#[_move_to_mouse(), snake_direction, left, -left]
	var goal_dir = goal_unclamped.clampi(-1, 1)
	for dir in dumb_paths:
		if dir != -snake_direction && not (_check_cone_path(goal_dir, dir,
		snake_body[0] + dir, snake_cone_step, false, DUMB_CONE_DEPTH
		)):
			return dir 
	for dir in smart_paths:
		if dir != -snake_direction && not (_check_cone_path(goal_dir, dir,
		snake_body[0] + dir, snake_cone_step, true, SMART_CONE_DEPTH
		)):
			return dir 
	return snake_direction

## returns if there are any cells in the given depth in a cone defined by step, start, and dir.
## if is_smart, returns if there are any blockers in the whole cone. 
## If not, will only check along goal_dir, and is essentially "blind" outside of it
func _check_cone_path(goal_dir: Vector2i, dir: Vector2i, 
					start: Vector2i, step: Vector2i, 
					is_smart:bool, depth: int) -> bool:
	if not is_smart && !(goal_dir.x == dir.x or goal_dir.y == dir.y):
		#print("dumb snake hates directions: ", goal_dir, " ", dir)
		return true #goal dir and dir do not align. treat as blocked!
	var body_minus_tail = snake_body.slice(0, -1)
	# step X is forward, Y step is perp. if dumb, do not garuntee perp check - only check in the right dir
	# turn that into a real step w/ change of basis. 
	var perp_dir = Vector2i(-dir.y, dir.x)
	var dir_fixed = dir + perp_dir if is_smart else goal_dir
	#print(("smart snake says: " if is_smart else "dumb snake says"), 
	#step, " along ", dir + perp_dir, " (from ", dir, ") is now ", dir_fixed)
	
	# loop over cells inside cone
	for d in range(depth + 1):
		for x in range(d * step.x, d * step.x + step.x):
			for y in range((step.y * d) + 1):
				# d and w define depth and width. we check the cell along dir_fixed
				# if we're smart, check along dir_fixed * -perp as well
				var cell = start + (Vector2i(x, y) * dir_fixed)
				#print(d, " x:", x, " y: ", y, " -> ", cell)
				if cell in body_minus_tail || (is_smart && _is_wall(cell)):
					#print(cell, " is a blocker")
					return true
				if is_smart:
					cell = start + (Vector2i(x, y) * (dir_fixed + (-2 * perp_dir)))
					if cell in body_minus_tail || (is_smart && _is_wall(cell)):
						#print(cell, " is a blocker")
						return true
				# seen cell is not in body
	return false

func _is_wall(cell: Vector2i) -> bool:
	return cell.x < 0 or cell.y < 0 or cell.x >= grid_size.x or cell.y >= grid_size.y

func move_snake():
	$Snake.clear()
	var new_head = snake_body[0] + snake_direction
	snake_body.push_front(new_head)
	if $Apples.take(new_head):
		$Apples.respawn(grid_size, snake_body + [player.apple_tile])
		if(tick.get_wait_time() > 0.2):
			sound_controller.play_sound(SoundController.SoundNames.SNK_EAT_APPLE)
			tick.set_wait_time(tick.get_wait_time() - 0.01)
			print(tick.get_wait_time())
	else:
		snake_body.pop_back()
		
func draw_snake():
#	for block in snake_body:
#		$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,false,false,false,Vector2i(8,0))

	for block_index in snake_body.size():
		var block = snake_body[block_index]
		
		if block_index == 0:
			var head_dir = relation2(snake_body[1],snake_body[0])
			if head_dir == 'right': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(2,0), 0)
			if head_dir == 'left': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(2,0), 1)
			if head_dir == 'top': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(2,0), 3)
			if head_dir == 'bottom': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(2,0), 2)
		elif block_index == snake_body.size() - 1:
			var tail_dir = relation2(snake_body[-1],snake_body[-2])
			if tail_dir == 'right': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(0,0), 0)
			if tail_dir == 'left': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(0,0), 1)
			if tail_dir == 'top': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(0,0), 3)
			if tail_dir == 'bottom': 
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(0,0), 2)
		
		else:
			var previous_block = snake_body[block_index + 1] - block
			var next_block = snake_body[block_index - 1] - block
			
			if previous_block.x == next_block.x:
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(4,0), 1)
			elif previous_block.y == next_block.y:
				$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(4,0), 0)
			else:
				if previous_block.x == -1 and next_block.y == -1 or next_block.x == -1 and previous_block.y == -1:
					$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(5,0), 3)
				if previous_block.x == -1 and next_block.y == 1 or next_block.x == -1 and previous_block.y == 1:
					$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(5,0), 1)
				if previous_block.x == 1 and next_block.y == -1 or next_block.x == 1 and previous_block.y == -1:
					$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(5,0), 2)
				if previous_block.x == 1 and next_block.y == 1 or next_block.x == 1 and previous_block.y == 1:
					$Snake.set_cell(Vector2i(block.x,block.y),SNAKE,Vector2i(5,0), 0)

func relation2(first_block:Vector2i,second_block:Vector2i):
	var block_relation = second_block - first_block
	if block_relation == Vector2i(-1,0): return 'left'
	if block_relation == Vector2i(1,0): return 'right'
	if block_relation == Vector2i(0,1): return 'bottom'
	if block_relation == Vector2i(0,-1): return 'top'
	return ''

func _player_lose():
	var head = snake_body[0]
	if head == player.apple_tile:
		player.freeze()
		print("player die")
		return true
	return false
	
func _snake_lose():
	var head = snake_body[0]
	# snake leaves the screen
	#print(head)
	
	if _is_wall(head):
		player.freeze()
		print("snake die")
		return true
		
	# snake bites its own tail
	for block in snake_body.slice(1):
		if block == head:
			print("snake die")
			player.freeze()
			return true
	return false

func show_win(win: bool):
	tick.stop()
	%EndLabel.text = "YOU WIN" if win else "YOU LOSE"
	%EndLabel.add_theme_color_override("font_color", Color.GREEN if win else Color.RED)
	if(win):
		await get_tree().create_timer(1.35).timeout
		sound_controller.play_sound(SoundController.SoundNames.WON)
	else:
		await get_tree().create_timer(2.6).timeout
		sound_controller.play_sound(SoundController.SoundNames.LOST)
	%EndLayer.visible = true
	%DoneButton.connect("pressed", func(): emit_signal("game_over", win), CONNECT_ONE_SHOT)
