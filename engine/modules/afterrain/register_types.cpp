#include "register_types.h"

#include "afterrain_atmosphere.h"
#include "afterrain_field.h"
#include "afterrain_detail.h"
#include "afterrain_camera.h"
#include "afterrain_lens.h"
#include "screen_effects.h"
#include "effect_lights.h"
#include "collapse_motion.h"
#include "afterrain_damage.h"
#include "afterrain_buildings.h"
#include "plume_grid.h"
#include "afterrain_page.h"
#include "core/object/class_db.h"

void initialize_afterrain_module(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(AfterRainAtmosphere);
		GDREGISTER_CLASS(AfterRainPage);
		GDREGISTER_CLASS(AfterRainDetail);
		GDREGISTER_CLASS(AfterRainCamera);
		GDREGISTER_CLASS(AfterRainLens);
		GDREGISTER_CLASS(AfterRainScreenEffects);
		GDREGISTER_CLASS(AfterRainEffectLights);
		GDREGISTER_CLASS(AfterRainCollapse);
		GDREGISTER_CLASS(AfterRainField);
		GDREGISTER_CLASS(AfterRainDamage);
		GDREGISTER_CLASS(AfterRainBuildings);
		GDREGISTER_CLASS(AfterRainPlumeGrid);
	}
}

void uninitialize_afterrain_module(ModuleInitializationLevel p_level) {}
