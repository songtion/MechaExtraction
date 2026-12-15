#include "afterrain_camera.h"
#include "core/object/class_db.h"
#include "scene/resources/3d/world_3d.h"
#include "servers/physics_3d/physics_server_3d.h"

void AfterRainCamera::_bind_methods() {
	ClassDB::bind_method(D_METHOD("configure", "offset", "fov", "collision_mask"), &AfterRainCamera::configure);
	ClassDB::bind_method(D_METHOD("rest", "camera", "target", "view"), &AfterRainCamera::rest);
	ClassDB::bind_method(D_METHOD("follow", "camera", "target", "velocity", "view", "delta", "rush", "mode"), &AfterRainCamera::follow);
	ClassDB::bind_method(D_METHOD("reset"), &AfterRainCamera::reset);
}

AfterRainCamera::AfterRainCamera() {
	probe.instantiate();
	probe->set_radius(.175f);
}

void AfterRainCamera::configure(Vector3 offset, float fov, uint32_t collision_mask) {
	ERR_FAIL_COND(!offset.is_finite() || !Math::is_finite(fov));
	home = offset;
	field = CLAMP(fov, 5.f, 155.f);
	mask = collision_mask;
	reset();
}

float AfterRainCamera::clearance(Camera3D *camera, Vector3 pivot, Vector3 arm) {
	if (!camera->is_inside_tree() || arm.is_zero_approx()) {
		return 1.f;
	}
	PhysicsDirectSpaceState3D *space = camera->get_world_3d()->get_direct_space_state();
	ERR_FAIL_NULL_V(space, 0.f);
	PhysicsDirectSpaceState3D::ShapeParameters sweep;
	sweep.shape_rid = probe->get_rid();
	sweep.collision_mask = mask;
	sweep.transform.origin = pivot;
	sweep.motion = arm;
	sweep.margin = .012f;
	real_t safe = 1, unsafe = 1;
	space->cast_motion(sweep, safe, unsafe);
	// A sweep alone ignores bodies overlapping its starting position.
	PhysicsDirectSpaceState3D::RayParameters ray;
	ray.from = pivot;
	ray.to = pivot + arm;
	ray.collision_mask = mask;
	ray.hit_from_inside = true;
	PhysicsDirectSpaceState3D::RayResult result;
	if (space->intersect_ray(ray, result)) {
		safe = MIN(safe, (pivot.distance_to(result.position) - .18f) / arm.length());
	}
	return CLAMP(safe, 0.f, 1.f);
}

Vector3 AfterRainCamera::rest(Camera3D *camera, Vector3 at, Basis view) {
	ERR_FAIL_NULL_V(camera, at);
	Vector3 pivot = at + Vector3(0, home.y, 0);
	Vector3 arm = view.xform(Vector3(home.x, 0, home.z));
	arm_scale = clearance(camera, pivot, arm);
	return pivot + arm * arm_scale;
}

void AfterRainCamera::follow(Camera3D *camera, Vector3 at, Vector3 velocity, Basis view, float delta, float rush, int mode) {
	ERR_FAIL_NULL(camera);
	ERR_FAIL_COND(!at.is_finite() || !view.is_finite() || !velocity.is_finite() || !Math::is_finite(delta) || !Math::is_finite(rush));
	delta = MAX(0.f, delta);
	rush = CLAMP(rush, 0.f, 1.f);
	const bool aim = mode & 1, crouch = mode & 2, cover = mode & 4, orbit = mode & 8;
	bool cut = !initialized || focus.distance_squared_to(at) > 9.f;
	initialized = true;
	float zoom = cut ? 1.f : 1.f - Math::exp(-(aim ? 16.f : 10.f) * delta);
	float side = CLAMP(view.get_column(0).dot(velocity) * .026f, -.22f, .22f);
	Vector3 goal(orbit ? 0.f : aim ? .71f : cover ? .89f : home.x + side,
			orbit ? .88f : crouch ? 1.06f : aim ? 1.46f : home.y,
			orbit ? 3.f : aim ? 2.21f : cover ? 3.36f : home.z + rush * .32f);
	rig = rig.lerp(goal, zoom);
	camera->set_fov(Math::lerp(float(camera->get_fov()), aim ? 42.f : field + rush * 11.f, zoom));
	Vector3 lag = cut ? Vector3() : focus - at;
	lag.x *= Math::exp(-(aim ? 44.f : 23.f) * delta);
	lag.z *= Math::exp(-(aim ? 44.f : 23.f) * delta);
	lag.y *= Math::exp(-(Math::abs(lag.y) < .12f ? 9.f : 22.f) * delta);
	focus = at + lag.limit_length(aim ? .08f : .29f);
	Vector3 pivot = at + Vector3(0, rig.y, 0);
	Vector3 arm = view.xform(Vector3(rig.x, 0, rig.z)) + focus - at;
	float safe = clearance(camera, pivot, arm);
	arm_scale = cut ? safe : MIN(safe, Math::lerp(arm_scale, safe, 1.f - Math::exp(-6.8f * delta)));
	camera->set_global_transform(Transform3D(view, pivot + arm * arm_scale));
}
