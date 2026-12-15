#include "afterrain_atmosphere.h"

#include "core/object/class_db.h"

void AfterRainAtmosphere::_bind_methods() {
	ClassDB::bind_method(D_METHOD("configure", "environment", "light", "profile", "forward_plus", "local_gi"), &AfterRainAtmosphere::configure);
	ClassDB::bind_method(D_METHOD("weather", "state", "seconds"), &AfterRainAtmosphere::weather);
}

void AfterRainAtmosphere::configure(const Ref<Environment> &p_environment, DirectionalLight3D *p_light, const Dictionary &p_profile, bool p_forward, bool p_local_gi) {
	ERR_FAIL_COND(p_environment.is_null() || !p_light);
	environment = p_environment;
	light_id = p_light->get_instance_id();
	auto scalar = [&](const char *key, float value) -> float {
		float v = p_profile.get(key, value);
		return Math::is_finite(v) && v >= 0 ? v : value;
	};
	sheltered = p_profile.get("sheltered", false);
	fog = p_profile.get("fog", Color::html("a9c8c0"));
	ambient = p_profile.get("ambient", Color::html("afc5dc"));
	beam = p_profile.get("sun", Color::html("ffe6ba"));
	density = scalar("density", .00255f);
	volume = scalar("volume", .00248f);
	fill = scalar("fill", .445f);
	direct = scalar("direct", 3.02f);
	softness = scalar("softness", 1.10f);

	Environment &e = *environment.ptr();
	e.set_ambient_source(Environment::AMBIENT_SOURCE_COLOR);
	e.set_tonemapper(Environment::TONE_MAPPER_ACES);
	e.set_tonemap_exposure(scalar("exposure", 1.015f));
	e.set_tonemap_white(3.26f);
	e.set_adjustment_enabled(true);
	e.set_adjustment_saturation(scalar("saturation", 1.f));
	e.set_fog_enabled(true);
	e.set_fog_sun_scatter(.065f);
	e.set_fog_sky_affect(.08f);
	e.set_fog_light_energy(.59f);
	e.set_volumetric_fog_enabled(p_forward);
	e.set_volumetric_fog_albedo(p_profile.get("scatter", Color::html("c0daca")));
	e.set_volumetric_fog_anisotropy(MIN(scalar("anisotropy", .39f), .95f));
	e.set_volumetric_fog_length(scalar("reach", 122.f));
	e.set_volumetric_fog_ambient_inject(scalar("fog_fill", .215f));
	e.set_volumetric_fog_sky_affect(.11f);
	e.set_volumetric_fog_temporal_reprojection_amount(.84f);
	e.set_ssao_enabled(p_forward);
	e.set_ssao_radius(.86f);
	e.set_ssao_intensity(1.92f);
	e.set_ssao_detail(.76f);
	e.set_ssao_sharpness(.94f);
	e.set_ssao_direct_light_affect(.16f);
	e.set_ssr_enabled(p_forward);
	e.set_ssr_depth_tolerance(.135f);
	e.set_ssr_fade_out(2.1f);
	e.set_ssr_max_steps(36);
	e.set_glow_enabled(true);
	e.set_glow_intensity(scalar("bloom", .49f));
	e.set_glow_hdr_bleed_threshold(scalar("threshold", 1.82f));
	e.set_glow_hdr_luminance_cap(6.f);
	e.set_ssil_enabled(false);
	e.set_sdfgi_enabled(p_forward);
	e.set_sdfgi_cascades(3);
	e.set_sdfgi_min_cell_size(1.f);
	e.set_sdfgi_use_occlusion(true);
	e.set_sdfgi_bounce_feedback(.46f);
	e.set_sdfgi_energy(p_local_gi ? .78f : .99f);
	e.set_sdfgi_read_sky_light(!sheltered);

	p_light->set_rotation_degrees(p_profile.get("rotation", Vector3(-34, -24, 0)));
	p_light->set_bake_mode(Light3D::BAKE_DYNAMIC);
	p_light->set_shadow(true);
	p_light->set_param(Light3D::PARAM_VOLUMETRIC_FOG_ENERGY, scalar("beam", 1.21f));
	p_light->set_param(Light3D::PARAM_SHADOW_BIAS, .052f);
	p_light->set_param(Light3D::PARAM_SHADOW_NORMAL_BIAS, .82f);
	p_light->set_param(Light3D::PARAM_SHADOW_OPACITY, .985f);
	p_light->set_param(Light3D::PARAM_SHADOW_MAX_DISTANCE, scalar("shadows", 115.f));
	p_light->set_param(Light3D::PARAM_SHADOW_SPLIT_1_OFFSET, .081f);
	p_light->set_param(Light3D::PARAM_SHADOW_SPLIT_2_OFFSET, .206f);
	p_light->set_param(Light3D::PARAM_SHADOW_SPLIT_3_OFFSET, .486f);
	p_light->set_blend_splits(true);
	last = Vector4(-1, -1, -1, -1);
	last_power = -1;
	weather(Vector4(), 0.);
}

void AfterRainAtmosphere::weather(const Vector4 &p_state, double p_seconds) {
	DirectionalLight3D *key = Object::cast_to<DirectionalLight3D>(ObjectDB::get_instance(light_id));
	if (!key || environment.is_null() || !p_state.is_finite() || !Math::is_finite(p_seconds)) {
		return;
	}
	// Rain, snowfall, standing water and snow cover. Puddles age independently
	// of cloud cover and must not trigger a sky update on every frame.
	const Vector4 state = sheltered ? Vector4() : p_state.clamp(Vector4(), Vector4(1, 1, 1, 1));
	const float storm = MIN(1.f, state.x + state.y);
	const float overcast = MAX(storm, state.w * .34f);
	const float drift = sheltered ? 0.f : .0563f * Math::sin(.19 * p_seconds) + .0245f * Math::sin(.43 * p_seconds);
	const float power = direct * (1.f + drift) * (1.f - .64f * overcast);
	if (Math::abs(power - last_power) > .0001f) {
		key->set_param(Light3D::PARAM_ENERGY, power);
		last_power = power;
	}
	if (last.x == state.x && last.y == state.y && last.w == state.w) {
		return;
	}
	last = state;
	environment->set_fog_density(density + .0048f * state.x + .0095f * state.y);
	environment->set_volumetric_fog_density(volume + .00192f * storm);
	environment->set_fog_light_color(fog.lerp(Color::html("bdccda"), state.y));
	environment->set_ambient_light_color(ambient.lerp(Color::html("b9c8cf"), overcast));
	environment->set_ambient_light_energy(fill + .115f * overcast);
	key->set_color(beam.lerp(Color::html("e1ecf6"), overcast));
	key->set_param(Light3D::PARAM_SHADOW_BLUR, softness + .76f * overcast);
}
