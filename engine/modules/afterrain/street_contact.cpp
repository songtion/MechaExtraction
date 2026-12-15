#include "afterrain_detail.h"

// Static street receivers only. A pair of vectors describes each footprint:
// centre XZ and half spans, then local X direction, corner factor, occlusion.
// The texture stores occlusion, so the stock renderer can use black as neutral.
Ref<Image> AfterRainDetail::ground_contacts(const PackedVector4Array &shapes) const {
	ERR_FAIL_COND_V(shapes.size() % 2, Ref<Image>());
	constexpr int size = 4096;
	constexpr float scale = size / 1024.f;
	PackedByteArray pixels;
	pixels.resize(size * size);
	pixels.fill(0);
	uint8_t *coverage = pixels.ptrw();
	for (int i = 0; i < shapes.size(); i += 2) {
		const Vector4 a = shapes[i], b = shapes[i + 1];
		if (!a.is_finite() || !b.is_finite() || a.z <= 0 || a.w <= 0 || MAX(a.z, a.w) > 12 ||
				Math::abs(a.x) > 526 || Math::abs(a.y) > 526) {
			continue;
		}
		Vector2 center(a.x, a.y), extent(a.z, a.w);
		Vector2 u = Vector2(b.x, b.y).normalized();
		if (u.is_zero_approx()) {
			continue;
		}
		Vector2 v(-u.y, u.x);
		float round = extent.min_axis_index() == 0 ? extent.x : extent.y;
		round *= CLAMP(b.z, 0.f, 1.f);
		float penumbra = CLAMP(MIN(a.z, a.w) * .73f, .16f, .43f);
		Vector2 pixel = center * scale + Vector2(size / 2, size / 2);
		Vector2 span = (u.abs() * extent.x + v.abs() * extent.y + Vector2(penumbra, penumbra)) * scale;
		Vector2i lo = (pixel - span).floor(), hi = (pixel + span).ceil();
		for (int y = MAX(0, lo.y); y < MIN(size, hi.y); ++y) {
			for (int x = MAX(0, lo.x); x < MIN(size, hi.x); ++x) {
				Vector2 delta = (Vector2(x + .5f, y + .5f) - pixel) / scale;
				Vector2 q = Vector2(delta.dot(u), delta.dot(v)).abs() - extent + Vector2(round, round);
				float distance = q.max(Vector2()).length() + MIN(MAX(q.x, q.y), 0.f) - round;
				float amount = 1.f - Math::smoothstep(-.11f, penumbra, distance);
				uint8_t value = uint8_t(255.f * amount * CLAMP(b.w, 0.f, 1.f));
				uint8_t &present = coverage[y * size + x];
				present = MAX(present, value);
			}
		}
	}
	return Image::create_from_data(size, size, false, Image::FORMAT_R8, pixels);
}
