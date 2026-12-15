#include "afterrain_lens.h"
#include "core/object/class_db.h"
#include "scene/resources/3d/world_3d.h"
#include "servers/physics_3d/physics_server_3d.h"

void AfterRainLens::_bind_methods() {
	ClassDB::bind_method(D_METHOD("sample", "camera", "delta", "aim", "mask"), &AfterRainLens::sample);
	ClassDB::bind_method(D_METHOD("update", "camera", "subject", "delta", "aim", "framed", "viewport_height"), &AfterRainLens::update);
	ClassDB::bind_method(D_METHOD("reset"), &AfterRainLens::reset);
}

void AfterRainLens::sample(Camera3D *camera, float delta, bool aim, uint32_t mask) {
	ERR_FAIL_COND(!camera || !camera->is_inside_tree() || !Math::is_finite(delta));
	Vector3 eye = camera->get_global_position();
	timer -= MAX(0.f, delta);
	if (timer > 0 && sampled.distance_squared_to(eye) < 4.f) {
		return;
	}
	PhysicsDirectSpaceState3D *space = camera->get_world_3d()->get_direct_space_state();
	ERR_FAIL_NULL(space);
	PhysicsDirectSpaceState3D::RayParameters ray;
	sampled = eye;
	timer = aim ? .033f : .066f;
	ray.from = eye;
	ray.to = eye - camera->get_global_basis().get_column(2) * 130.f;
	ray.collision_mask = mask;
	ray.collide_with_areas = true;
	PhysicsDirectSpaceState3D::RayResult result;
	depth = space->intersect_ray(ray, result) ? MAX(.45f, eye.distance_to(result.position)) : 84.f;
}

float AfterRainLens::update(Camera3D *camera, Vector3 subject, float delta, bool aim, bool framed, float viewport_height) {
	ERR_FAIL_COND_V(!camera || !subject.is_finite() || !Math::is_finite(delta) || !Math::is_finite(viewport_height), focus);
	Ref<CameraAttributesPractical> lens = camera->get_attributes();
	if (lens.is_null()) {
		ERR_FAIL_COND_V(camera->get_attributes().is_valid(), focus);
		lens.instantiate();
		camera->set_attributes(lens);
	}
	const Vector3 eye = camera->get_global_position();
	bool cut = !valid || previous.distance_squared_to(eye) > 16.f;
	valid = true;
	previous = eye;
	auto ease = [&](float rate) { return cut ? 1.f : 1.f - Math::exp(-MAX(0.f, delta) * rate); };
	zoom = Math::lerp(zoom, aim ? 1.f : 0.f, ease(10));
	float distance = MAX(.5f, (eye - subject).dot(camera->get_global_basis().get_column(2)));
	float target = framed ? distance : Math::lerp(CLAMP(depth, 3.6f, 23.f), depth, zoom);
	// Smooth diopters to avoid a sudden rack to infinity on a miss.
	focus = 1.f / Math::lerp(1.f / focus, 1.f / target, ease(8 + 6 * zoom));
	float close = 1.f - Math::smoothstep(2.4f, 8.f, focus);
	float amount = framed ? .131f : Math::lerp(.011f, .072f, zoom) + close * (.009f + .070f * zoom);
	aperture = Math::lerp(aperture, amount * CLAMP(viewport_height / 1080.f, .7f, 1.8f), ease(9));
	float near_limit = CLAMP(focus * .5f, .28f, MAX(.3f, distance - .75f));
	lens->set_dof_blur_near_enabled(true);
	lens->set_dof_blur_far_enabled(true);
	lens->set_dof_blur_near_distance(near_limit);
	lens->set_dof_blur_near_transition(near_limit * .87f);
	lens->set_dof_blur_far_distance(focus + (framed ? 1.2f : Math::lerp(13.5f, 1.05f, zoom)));
	lens->set_dof_blur_far_transition(framed ? 13.f : Math::lerp(86.f, 12.f, zoom) + focus * .41f);
	lens->set_dof_blur_amount(aperture);
	return focus;
}
