@tool
extends EditorPlugin

class BakeExport extends EditorExportPlugin:
	const Baker=preload("res://addons/afterrain_bake/baker.gd")

	func _get_name() -> String:
		return "DeepBlueCollapse"

	func _export_begin(_features:PackedStringArray,_debug:bool,_path:String,_flags:int):
		var bytes:=Baker.new().compile_library()
		if not bytes.is_empty(): add_file(Baker.PATH,bytes,false)

	func _export_file(path:String,_type:String,_features:PackedStringArray):
		if path==Baker.PATH or path=="res://scripts/afterrain/fx/glass_break.gd" or path.begins_with("res://addons/afterrain_bake/"):
			skip()

var exporter:BakeExport

func _enter_tree():
	exporter=BakeExport.new()
	add_export_plugin(exporter)

func _exit_tree():
	remove_export_plugin(exporter)
