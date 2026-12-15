#include "building_mask.h"

#include "fracture_patterns.h"

bool BuildingMask::load(const Dictionary &data) {
	contours = data.get("contours",PackedColorArray());
	return contours.size() == FracturePatterns::COUNT * 256;
}

void BuildingMask::add(const AABB &bounds, int code) {
	for (const Cut &existing : cuts) {
		if (existing.code == 0 && existing.box.encloses(bounds)) {
			return;
		}
	}
	cuts.push_back({bounds,code});
}

Ref<Image> BuildingMask::encode() const {
	constexpr int GRID = 36;
	constexpr int WIDTH = 256;
	auto cell = [](float p) { return CLAMP(int(Math::floor(p / 32.f)) + 18, 0, 35); };
	Vector<int> heads;
	heads.resize(GRID * GRID);
	heads.fill(-1);
	Vector<Color> spans;
	for (const Cut &cut : cuts) {
		const AABB &box = cut.box;
		Vector3 lo = box.position, hi = box.get_end();
		for (int z = cell(lo.z); z <= cell(hi.z); z++) {
			for (int x = cell(lo.x); x <= cell(hi.x); x++) {
				int i = x + GRID * z;
				int prev = heads[i];
				heads.write[i] = spans.size();
				spans.push_back(Color(lo.x, lo.y, lo.z, prev));
				spans.push_back(Color(hi.x, hi.y, hi.z, cut.code));
			}
		}
	}
	Ref<Image> out = Image::create_empty(WIDTH, GRID + contours.size()/WIDTH + MAX(128, int((spans.size() + WIDTH - 1) / WIDTH)), false, Image::FORMAT_RGBAF);
	for (int i = 0; i < heads.size(); i++) {
		out->set_pixel(i % GRID, i / GRID, Color(heads[i], 0, 0));
	}
	for (int i = 0; i < spans.size(); i++) {
		out->set_pixel(i % WIDTH, GRID + i / WIDTH, spans[i]);
	}
	// The last rows are indexed backwards from the atlas height.
	for (int i = 0; i < contours.size(); ++i) {
		out->set_pixel(i % WIDTH, out->get_height()-1-i/WIDTH, contours[i]);
	}
	return out;
}
