#include "collapse_motion.h"
#include "core/object/class_db.h"

void AfterRainCollapse::_bind_methods() {
	ClassDB::bind_static_method("AfterRainCollapse", D_METHOD("release", "pieces", "pose", "lean", "point", "gravity"), &AfterRainCollapse::release);
	ClassDB::bind_static_method("AfterRainCollapse", D_METHOD("split", "pieces", "pose", "center", "contact", "speed", "velocity", "spin"), &AfterRainCollapse::split);
	ClassDB::bind_static_method("AfterRainCollapse", D_METHOD("transfer", "speed", "mass"), &AfterRainCollapse::transfer);
}

static const Vector3 up_axis(0, 1, 0);

Dictionary AfterRainCollapse::release(const Array &pieces, Transform3D pose, Vector3 lean, Vector3 point, float gravity) {
	Dictionary result;
	if (pieces.is_empty() || !pose.is_finite() || !point.is_finite() || !lean.is_finite() || !Math::is_finite(gravity)) {
		return result;
	}
	AABB extent;
	for (int i = 0; i < pieces.size(); ++i) {
		const Dictionary item = pieces[i];
		const AABB bounds = item.get("bounds", AABB());
		if (!bounds.has_volume() || !bounds.is_finite()) {
			return result;
		}
		extent = i == 0 ? bounds : extent.merge(bounds);
	}
	lean.y = 0;
	const float height = extent.size.y;
	const float reach = lean.normalized().abs().dot(extent.size) * .5f;
	const float arm = MIN(lean.length(), reach);
	const float inertia = (height * height + 4.f * reach * reach) / 12.f + arm * arm;
	const float rate = Math::sqrt(2.f * MAX(0.f, gravity) * MIN(.83f, arm * .14f) / MAX(.1f, inertia));
	const Vector3 spin = pose.basis.xform(up_axis.cross(lean.normalized()) * MIN(rate, .85f));
	const Vector3 drift = spin.cross(pose.basis.get_column(1) * height * .5f);
	PackedInt32Array lower, upper;
	PackedVector3Array motion;
	AABB rest;
	float mass = 0.f;
	for (int i = 0; i < pieces.size(); ++i) {
		const Dictionary item = pieces[i];
		const AABB bounds = item["bounds"];
		if (height > 4.8f && bounds.position.y > extent.position.y + .25f) {
			rest = upper.is_empty() ? bounds : rest.merge(bounds);
			upper.push_back(i);
			mass += float(item.get("volume", bounds.get_volume())) * 2240.f;
			continue;
		}
		const Vector3 dim = bounds.size;
		const Vector3 offset = pose.basis.xform(bounds.get_center() - extent.get_center());
		Vector3 side = Vector3(offset.x, 0, offset.z).normalized();
		float twist = 0.f, crush = 0.f;
		// Resolve the impulse along the actual thin axis of the wall.
		// A direct strike folds inward. Eccentric hits twist the jamb.
		if (MIN(dim.x, dim.z) < dim.y * .36f) {
			const int axis = dim.x < dim.z ? 0 : 2;
			if (Math::abs(bounds.get_center()[axis]) > .0001f) {
				side = pose.basis.get_column(axis) * (bounds.get_center()[axis] > 0.f ? 1.f : -1.f);
				const Vector3 load = point - pose.xform(bounds.get_center());
				const float eccentric = load.dot(up_axis.cross(side)) / MAX(.3f, dim[2 - axis]);
				crush = Math::exp(-.92f * eccentric * eccentric - Math::abs(load.dot(side)) * .54f);
				twist = CLAMP(eccentric, -1.f, 1.f) * crush;
			}
		}
		Vector3 velocity = drift + spin.cross(offset) + side * (MIN(1.7f, .35f + arm * .33f) - crush * 4.4f);
		velocity.y = MIN(-.24f, velocity.y);
		Vector3 turn = spin + up_axis.cross(side) * (MIN(.96f, .18f + arm * .15f) - crush * 2.6f);
		turn += up_axis * twist * 1.45f + side * twist * .62f;
		lower.push_back(i);
		motion.push_back(velocity);
		motion.push_back(turn);
	}
	result["lower"] = lower;
	result["upper"] = upper;
	result["motion"] = motion;
	result["core"] = rest;
	result["mass"] = mass;
	result["velocity"] = drift - up_axis * .24f;
	result["spin"] = spin;
	return result;
}

PackedVector3Array AfterRainCollapse::split(const Array &pieces, Transform3D pose, Vector3 center, Vector3 contact, float speed, Vector3 incident, Vector3 spin) {
	PackedVector3Array result;
	for (int i = 0; i < pieces.size(); ++i) {
		const Dictionary item = pieces[i];
		const AABB bounds = item["bounds"];
		const Vector3 at = pose.xform(bounds.get_center());
		const Vector3 delta = at - contact;
		const Vector3 projected(delta.x, 0, delta.z);
		const float shock = CLAMP(speed * .22f, 0.f, 2.8f) * Math::exp(-.092f * delta.length());
		const Vector3 lever = projected.limit_length(MAX(.25f, MAX(bounds.size.x, bounds.size.z) * .5f));
		Vector3 velocity = incident + spin.cross(at - center);
		velocity.y = CLAMP(velocity.y * .48f, -6.f, 1.f);
		result.push_back(velocity + projected.normalized() * shock);
		result.push_back(spin + up_axis.cross(lever) * (shock * 3.f / MAX(.5f, bounds.size.length_squared() * .25f)));
		result.push_back(Vector3(shock, 0, 0));
	}
	return result;
}

// x: incident energy, y: load into the contacted frame, z: secondary
// wall damage. The contact speed is the closing component at the manifold.
Vector3 AfterRainCollapse::transfer(float speed, float mass) {
	if (!(speed > 0.f && mass > 0.f) || !Math::is_finite(speed * speed * mass)) {
		return Vector3();
	}
	const float work = .5f * mass * speed * speed;
	return Vector3(work, MIN(6.f, work / 4800.f) + MIN(2.f, mass * speed / 3400.f), MIN(2.6f, work / 125000.f));
}
