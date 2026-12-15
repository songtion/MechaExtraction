#include "structural_support.h"

Vector3 StructuralSupport::corner(int i) {
	return Vector3(i < 2 ? 1 : -1, 0, (i == 0 || i == 3) ? 1 : -1);
}

bool StructuralSupport::apply(const Vector3 &at, const Vector3 &size, float load) {
	const Vector3 radius = size * 0.5f;
	// Very broad podiums carry their load along many bays. Preserve local
	// damage but scale the moment transmitted to the whole footprint.
	const float bays = MAX(1.f, Math::sqrt(size.x * size.z) / 32.f);
	load /= bays;
	const float lever = 1.f / (1.f + .31f * MAX(0.f, at.y - 2.f));
	const Vector3 normalized(at.x / radius.x, 0, at.z / radius.z);
	int failed = 0;
	lost_corner = -1;
	float total = 0.f;
	Vector3 moment;
	for (int i = 0; i < 4; i++) {
		const Vector3 post = corner(i);
		const float share = 1.f / (1.f + .88f * normalized.distance_squared_to(post));
		const float before = strength[i];
		strength[i] = MAX(0.f, strength[i] - load * share * lever);
		failed += strength[i] <= .001f;
		if (before > .001f && strength[i] <= .001f) {
			lost_corner = i;
		}
		moment -= post * radius * strength[i];
		total += strength[i];
	}
	// With no surviving posts the center of pressure is undefined. Keep
	// the horizontal direction of the last impact instead of a NaN.
	eccentricity = total > .01f ? moment / total : normalized * radius * .34f;
	return failed >= 2;
}

PackedFloat32Array StructuralSupport::state() const {
	PackedFloat32Array result;
	for (float s : strength) {
		result.push_back(s);
	}
	return result;
}
