#include "damage_atlas.h"

Ref<Image> DamageAtlas::encode(Ref<Image> field, const Site *sites, int count) {
	// 8 m cells. The maximum footprint is below half a cell, so at most
	// four references per site. Each cell stores a contiguous scan range.
	if (field.is_null()) {
		field = Image::create_empty(SIDE, SIDE + 6, false, Image::FORMAT_RGBAF);
	}
	field->fill(Color(0, 0, 0, 0));
	struct Span { int x0, z0, x1, z1; };
	Span cells[LIMIT];
	auto cell = [](float v) { return CLAMP(int(Math::floor(v / 8)) + SIDE / 2, 0, SIDE - 1); };
	for (int i = 0; i < count; i++) {
		const Site &site = sites[i];
		const Vector3 &p = site.position;
		const Vector3 &n = site.normal;
		field->set_pixel(i, SIDE, Color(p.x, p.y, p.z, site.radius));
		field->set_pixel(i, SIDE + 1, Color(n.x, n.y, n.z, site.kind));
		float extent = site.radius * 1.35f + 0.45f;
		cells[i] = {cell(p.x - extent), cell(p.z - extent), cell(p.x + extent), cell(p.z + extent)};
	}
	int cursor = 0;
	for (int i = 0; i < count; i++) {
		const Span &span = cells[i];
		for (int z = span.z0; z <= span.z1; z++) {
			for (int x = span.x0; x <= span.x1; x++) {
				if (field->get_pixel(x, z).g > 0) {
					continue;
				}
				int start = cursor;
				for (int j = i; j < count; j++) {
					const Span &s = cells[j];
					if (s.x0 <= x && x <= s.x1 && s.z0 <= z && z <= s.z1) {
						field->set_pixel(cursor % SIDE, SIDE + 2 + cursor / SIDE, Color(j, sites[j].strain, 0, 0));
						cursor++;
					}
				}
				field->set_pixel(x, z, Color(start, cursor - start, 0, 0));
			}
		}
	}
	return field;
}
