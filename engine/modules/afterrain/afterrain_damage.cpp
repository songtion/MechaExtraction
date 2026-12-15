#include "afterrain_damage.h"
#include "core/object/class_db.h"

void AfterRainDamage::_bind_methods() {
	ClassDB::bind_method(D_METHOD("impact", "at", "normal", "kind", "force", "region"), &AfterRainDamage::impact, DEFVAL(0));
	ClassDB::bind_method(D_METHOD("atlas"), &AfterRainDamage::atlas);
	ClassDB::bind_method(D_METHOD("size"), &AfterRainDamage::size);
}

int AfterRainDamage::impact(Vector3 p_at, Vector3 p_normal, int p_kind, float p_force, int64_t p_region) {
	// 1: glass, 2: masonry, 3: pipe, 4: pavement.
	if (!p_at.is_finite() || !p_normal.is_finite() || !Math::is_finite(p_force) ||
			p_normal.length_squared() < 0.01 || p_force <= 0 || p_kind < 1 || p_kind > 4 ||
			Math::abs(p_at.x) > 508 || Math::abs(p_at.z) > 508) {
		return -1;
	}
	p_normal.normalize();
	float force = MIN(p_force, 4.0f);
	int slot = -1;
	float nearest = 1e10f;
	for (int i = 0; i < count; i++) {
		const Site &other = sites[i];
		if (other.kind != p_kind || other.region != p_region || other.normal.dot(p_normal) < 0.85f) {
			continue;
		}
		Vector3 offset = p_at - other.position;
		float distance = offset.length();
		if (Math::abs(offset.dot(other.normal)) < 0.16f && distance < nearest &&
				distance < MAX(0.28f, other.radius * 0.86f)) {
			nearest = distance;
			slot = i;
		}
	}
	if (slot < 0) {
		if (count == DamageAtlas::LIMIT) {
			return -1; // Do not silently restore destroyed geometry.
		}
		slot = count++;
		sites[slot].position = p_at;
		sites[slot].normal = p_normal;
		sites[slot].kind = p_kind;
		sites[slot].region = p_region;
	}
	Site &site = sites[slot];
	if (site.strain >= 5.0f) {
		return -1;
	}
	site.strain = MIN(5.0f, site.strain + force);
	float growth = Math::sqrt(site.strain);
	switch (site.kind) {
		case 1: site.radius = 0.18f + 0.49f * growth; break;
		case 2: site.radius = site.strain < 1.0f ? 0.17f * growth : 0.82f * growth; break;
		case 3: site.radius = 0.31f + 0.35f * growth; break;
		case 4: site.radius = 0.51f * growth; break;
	}
	return slot;
}

Ref<Image> AfterRainDamage::atlas() {
	field = DamageAtlas::encode(field, sites, count);
	return field;
}
