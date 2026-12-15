#pragma once

#include "damage_atlas.h"
#include "core/object/ref_counted.h"

// Surface stamps persist for the life of a district. The material is immutable:
// repeated glass impacts must never excavate the wall beyond the opening.
class AfterRainDamage : public RefCounted {
	GDCLASS(AfterRainDamage, RefCounted);

	using Site = DamageAtlas::Site;
	Site sites[DamageAtlas::LIMIT];
	int count = 0;
	Ref<Image> field;

protected:
	static void _bind_methods();

public:
	int impact(Vector3 p_at, Vector3 p_normal, int p_kind, float p_force, int64_t p_region = 0);
	Ref<Image> atlas();
	int size() const { return count; }
};
