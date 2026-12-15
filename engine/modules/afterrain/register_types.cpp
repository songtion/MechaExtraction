#include "register_types.h"

#include "afterrain_field.h"
#include "afterrain_page.h"
#include "core/object/class_db.h"

void initialize_afterrain_module(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(AfterRainPage);
		GDREGISTER_CLASS(AfterRainField);
	}
}

void uninitialize_afterrain_module(ModuleInitializationLevel p_level) {}
