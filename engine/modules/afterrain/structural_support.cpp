#include "structural_support.h"

bool StructuralSupport::apply(const Vector3 &at, const Vector3 &size, float load) {
	const Vector3 radius = size * 0.5f;
	// Very broad podiums carry their load along many bays. Preserve local
	// damage but scale the moment transmitted to the whole footprint.
	const float bays = MAX(1.f, Math::sqrt(size.x * size.z) / 32.f);
	load /= bays;
	const float lever = 1.f / (1.f + .31f * MAX(0.f, at.y - 2.f));
	const Vector3 normalized(at.x / radius.x, 0, at.z / radius.z);
	int failed = 0;
	float total = 0.f;
	Vector3 moment;
	for (int i = 0; i < 4; i++) {
		const Vector3 corner(i < 2 ? 1 : -1, 0, (i == 0 || i == 3) ? 1 : -1);
		const float share = 1.f / (1.f + .88f * normalized.distance_squared_to(corner));
		strength[i] = MAX(0.f, strength[i] - load * share * lever);
		failed += strength[i] <= .001f;
		moment -= corner * radius * strength[i];
		total += strength[i];
	}
	eccentricity = moment / MAX(.01f, total);
	return failed >= 2;
}

PackedFloat32Array StructuralSupport::state() const {
	PackedFloat32Array result;
	for (float s : strength) {
		result.push_back(s);
	}
	return result;
}
