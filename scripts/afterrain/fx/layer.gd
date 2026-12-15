extends Resource
# One authored emitter. Event bits are shared with the stack in effects.gd.
@export_flags("Landing", "Footstep", "Boost", "Impact", "Spark", "Burst", "Flare", "Furnace", "Collapse") var events := 1
@export_enum("Dust", "Smoke", "Spark", "Wake", "Flash", "Ring", "Shock front", "Heat haze", "Fire", "Char") var shape := 0
@export_range(0.,150.) var rate := 0.
@export var size_over_life: Curve
@export var color_over_life: Gradient
@export_range(0.,18.) var turbulence := 0.
@export_range(0.,3.) var radius := 0.
@export_range(1, 64) var count := 8
@export_range(0., 1.) var delay := 0.
@export_range(.03, 2.) var life := .55
@export_range(.005, 8.) var diameter := .45
@export_range(0., 32.) var speed := 3.
@export_range(0., 180.) var cone := 65.
@export_range(-25., 12.) var lift := 0.
@export_range(0., 12.) var drag := 1.
@export var tint := Color.WHITE
@export_range(0., 1.) var inherit_color := 0.
@export_range(0., 8.) var light_energy := 0.
@export_range(.03, 1.5) var light_life := .17
