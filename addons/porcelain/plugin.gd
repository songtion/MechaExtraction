@tool
extends EditorPlugin

const ROOT := "res://Porcelain/"
const TOOL := "res://tools/porcelain/editor.cjs"
const STATES := {"new":"신규", "current":"설치 완료", "update":"업데이트 가능", "conflict":"로컬 변경 · 보호됨"}
const COLORS := {"new":"73c9ff", "current":"78dbb1", "update":"ffcb72", "conflict":"ff8989"}

var screen := VBoxContainer.new()
var grid := GridContainer.new()
var scroll := ScrollContainer.new()
var notice := Label.new()
var summary := Label.new()
var apply := Button.new()
var updates := Button.new()
var local := Button.new()
var refresh := Button.new()
var dialog := ConfirmationDialog.new()
var alias_field := LineEdit.new()
var source_id := ""
var commit := ""
var items: Array = []
var checks := {}
var worker := Thread.new()
var action := ""
var scale_factor: float

func _has_main_screen() -> bool:
	return true

func _get_plugin_name() -> String:
	return "PORCELAIN"

func _get_plugin_icon() -> Texture2D:
	return EditorInterface.get_base_control().get_theme_icon("Skeleton3D", "EditorIcons")

func _enter_tree():
	scale_factor = EditorInterface.get_editor_scale()
	screen.name = "PorcelainManager"
	screen.size_flags_vertical = Control.SIZE_EXPAND_FILL
	screen.add_theme_constant_override("separation", int(10 * scale_factor))
	EditorInterface.get_editor_main_screen().add_child(screen)
	screen.hide()
	var header := HFlowContainer.new()
	screen.add_child(header)
	_button(header, refresh, "목록 새로고침", _request.bind("list"))
	_button(header, local, "내 모델", _show_local)
	_button(header, updates, "업데이트만 선택", _select_updates)
	header.add_child(summary)
	scroll.size_flags_vertical = Control.SIZE_EXPAND_FILL
	scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
	screen.add_child(scroll)
	grid.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_theme_constant_override("h_separation", int(10 * scale_factor))
	grid.add_theme_constant_override("v_separation", int(10 * scale_factor))
	scroll.add_child(grid)
	scroll.resized.connect(_layout)
	var footer := HBoxContainer.new()
	screen.add_child(footer)
	notice.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	notice.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	notice.max_lines_visible = 3
	footer.add_child(notice)
	_button(footer, apply, "선택 항목 적용", _sync)
	screen.add_child(dialog)
	dialog.title = "수정용 사본 만들기"
	dialog.ok_button_text = "사본 만들기"
	alias_field.placeholder_text = "영문 소문자로 시작하는 2~40자 ID"
	dialog.add_child(alias_field)
	dialog.confirmed.connect(_fork)
	set_process(false)
	_count()
	if "--check-porcelain" in OS.get_cmdline_user_args() and DisplayServer.get_name() == "headless":
		var check = load("res://tools/porcelain/check-editor.gd").new()
		await check.run(self)

func _make_visible(visible: bool):
	screen.visible = visible
	if visible and commit.is_empty() and action.is_empty() and summary.text.is_empty():
		_request("list")

func _exit_tree():
	if worker.is_started():
		worker.wait_to_finish()
	screen.queue_free()

func _button(parent: Control, button: Button, title: String, callback: Callable):
	button.text = title
	button.pressed.connect(callback)
	parent.add_child(button)

func _layout():
	grid.columns = maxi(1, int((scroll.size.x - 16 * scale_factor) / (210 * scale_factor)))

func _message(value: String):
	notice.text = value
	notice.tooltip_text = value

func _execute(args: PackedStringArray) -> Dictionary:
	var output := []
	var code := OS.execute("node", args, output, true)
	var raw := "".join(output).strip_edges()
	if raw.begins_with("{"):
		var result = JSON.parse_string(raw)
		if result is Dictionary and (code == 0 or result.has("error")):
			return result
	return {"error": "Node.js 24와 Git 인증을 확인하세요. " + raw.left(500)}

func _request(command: String, args: Array = []):
	if not action.is_empty():
		return
	var argv := PackedStringArray([ProjectSettings.globalize_path(TOOL), command])
	argv.append_array(PackedStringArray(args))
	if worker.start(_execute.bind(argv)) != OK:
		_message("작업을 시작할 수 없습니다.")
		return
	action = command
	_message("GitHub 목록 확인 중…" if action == "list" else "파일 검사 및 적용 중…")
	refresh.disabled = true
	local.disabled = true
	grid.process_mode = Node.PROCESS_MODE_DISABLED
	_count()
	set_process(true)

func _process(_delta):
	if not worker.is_started():
		set_process(false)
		return
	if worker.is_alive():
		return
	set_process(false)
	var data: Dictionary = worker.wait_to_finish()
	var completed := action
	action = ""
	refresh.disabled = false
	local.disabled = false
	grid.process_mode = Node.PROCESS_MODE_INHERIT
	if data.has("error"):
		_message(data.error)
		_count()
		return
	if completed != "list":
		EditorInterface.get_resource_filesystem().scan()
	if completed == "fork":
		_show_local()
		_message("사본 생성 완료 · Custom/" + data.alias + " · 임포트가 끝나면 3D로 열 수 있습니다.")
	else:
		commit = data.commit
		items = data.items
		_show_catalog()
		if completed == "sync":
			_message("적용 완료 · " + ", ".join(data.applied) if data.applied else "이미 최신 버전입니다.")

func _clear():
	for child in grid.get_children():
		grid.remove_child(child)
		child.queue_free()
	checks.clear()
	scroll.scroll_vertical = 0

func _card(title: String, image: Image, detail: String) -> VBoxContainer:
	var panel := PanelContainer.new()
	panel.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	grid.add_child(panel)
	var body := VBoxContainer.new()
	panel.add_child(body)
	var portrait := TextureRect.new()
	portrait.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	portrait.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	portrait.custom_minimum_size.y = 144 * scale_factor
	if not image.is_empty():
		portrait.texture = ImageTexture.create_from_image(image)
	body.add_child(portrait)
	for line in [title, detail]:
		var label := Label.new()
		label.text = line
		label.tooltip_text = line
		label.text_overrun_behavior = TextServer.OVERRUN_TRIM_ELLIPSIS
		label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
		if line == detail:
			label.modulate.a = 0.72
		body.add_child(label)
	return body

func _show_catalog():
	_clear()
	var pending := 0
	for item in items:
		var image := Image.new()
		image.load_webp_from_buffer(Marshalls.base64_to_raw(item.preview))
		var detail := "%.1f MB  ·  %s" % [item.bytes / 1048576.0, item.revision.left(8)]
		if item.get("shaders", false):
			detail += "  ·  셰이더 변경" if item.shadersOnly else "  ·  셰이더 포함"
		var body := _card(item.name + "  ·  " + item.id, image, detail)
		var check := CheckBox.new()
		body.add_child(check)
		check.text = STATES[item.state]
		check.modulate = Color(COLORS[item.state])
		check.disabled = item.state not in ["new", "update"]
		check.tooltip_text = item.get("reason", item.get("installed", ""))
		if not check.disabled:
			checks[item.id] = check
			check.toggled.connect(func(_pressed): _count())
		if item.state == "update":
			pending += 1
		if item.has("installed"):
			_model_actions(body, "Library", item.id)
	summary.text = "전체 %d명   ·   업데이트 %d명" % [items.size(), pending]
	_message("신규 또는 업데이트할 인물을 체크하세요. 수정은 Custom 사본에서 진행하세요.")
	_count()

func _show_local():
	_clear()
	for folder in ["Custom", "Library"]:
		var base: String = ROOT + folder + "/"
		if not DirAccess.dir_exists_absolute(base):
			continue
		for id in DirAccess.get_directories_at(base):
			var path := base + id + "/"
			if id.begins_with(".") or not FileAccess.file_exists(path + "Character.glb"):
				continue
			var image := Image.new()
			if FileAccess.file_exists(path + "portrait.png"):
				image.load(ProjectSettings.globalize_path(path + "portrait.png"))
			var body := _card(id, image, folder)
			_model_actions(body, folder, id)
	summary.text = "로컬 모델 %d개" % grid.get_child_count()
	_message("사본은 원본 업데이트와 독립적입니다. GitHub 목록으로 돌아가려면 새로고침하세요.")
	_count()

func _model_actions(body: Control, folder: String, id: String):
	var path := ROOT + folder + "/" + id + "/"
	_button(body, Button.new(), "3D로 열기", _open.bind(path))
	if folder == "Library":
		_button(body, Button.new(), "수정용 사본 만들기", _prompt.bind(id))

func _open(path: String):
	var model := path + "Character.glb"
	if path.begins_with(ROOT + "Custom/") and FileAccess.file_exists(path + "Character.tscn"):
		model = path + "Character.tscn"
	if EditorInterface.get_resource_filesystem().is_scanning() or not ResourceLoader.exists(model, "PackedScene"):
		_message("임포트가 끝난 뒤 다시 열어 주세요. " + model)
		return
	EditorInterface.select_file(model)
	EditorInterface.open_scene_from_path(model, model.ends_with(".glb"))
	EditorInterface.set_main_screen_editor("3D")

func _prompt(id: String):
	source_id = id
	alias_field.text = id.left(33) + "-custom"
	dialog.popup_centered(Vector2i(380 * scale_factor, 90 * scale_factor))
	alias_field.grab_focus()
	alias_field.select_all()

func _fork():
	var alias := alias_field.text.strip_edges()
	var pattern := RegEx.create_from_string("^[a-z][a-z0-9_-]{1,39}$")
	if not pattern.search(alias) or not pattern.search(source_id):
		_message("ID는 영문 소문자로 시작하고 소문자, 숫자, -, _ 만 사용하세요 (2~40자).")
		return
	_request("fork", [source_id, alias])

func _select_updates():
	for item in items:
		if checks.has(item.id):
			checks[item.id].set_pressed_no_signal(item.state == "update")
	_count()

func _selected() -> Array:
	return checks.keys().filter(func(id): return checks[id].button_pressed)

func _count():
	var ids := _selected()
	var bytes := 0
	var pending := false
	for item in items:
		if item.id in ids:
			bytes += int(item.bytes)
		if checks.has(item.id) and item.state == "update":
			pending = true
	updates.disabled = not pending or not action.is_empty()
	apply.disabled = ids.is_empty() or not action.is_empty()
	apply.text = "선택 항목 적용" if ids.is_empty() else "%d명 적용  ·  %.1f MB" % [ids.size(), bytes / 1048576.0]

func _sync():
	_request("sync", [commit] + _selected())
