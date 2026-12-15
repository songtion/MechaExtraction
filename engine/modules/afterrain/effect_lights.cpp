#include "effect_lights.h"
#include "core/object/class_db.h"
#include "scene/3d/light_3d.h"

void AfterRainEffectLights::_bind_methods() {
	ClassDB::bind_method(D_METHOD("bind_lights", "lights"), &AfterRainEffectLights::bind_lights);
	ClassDB::bind_method(D_METHOD("pulse", "at", "color", "energy", "scale", "seconds"), &AfterRainEffectLights::pulse);
	ClassDB::bind_method(D_METHOD("advance", "delta"), &AfterRainEffectLights::advance);
}

void AfterRainEffectLights::bind_lights(const Array &lights) {
	pool.clear();
	for (int i = 0; i < lights.size(); ++i) {
		OmniLight3D *light = Object::cast_to<OmniLight3D>(static_cast<Object *>(lights[i]));
		if (light) {
			Flash flash;
			flash.node = light->get_instance_id();
			pool.push_back(flash);
			light->hide();
		}
	}
}

bool AfterRainEffectLights::pulse(Vector3 at, Color color, float energy, float scale, float duration) {
	if (!at.is_finite() || !(energy > 0 && duration > 0 && scale > 0) || !Math::is_finite(energy * scale * duration)) {
		return false;
	}
	const float peak = energy * Math::sqrt(scale);
	float weakest = peak;
	OmniLight3D *selected = nullptr;
	int slot = -1;
	for (int i = 0; i < pool.size(); ++i) {
		OmniLight3D *light = Object::cast_to<OmniLight3D>(ObjectDB::get_instance(pool[i].node));
		if (!light) {
			continue;
		}
		float strength = light->is_visible() ? light->get_param(Light3D::PARAM_ENERGY) : 0.f;
		if (strength <= weakest) {
			selected = light;
			slot = i;
			weakest = strength;
			if (strength <= 0.f) {
				break;
			}
		}
	}
	if (!selected) {
		return false;
	}
	Flash &pulse = pool.write[slot];
	pulse.color = color;
	pulse.peak = peak;
	pulse.life = duration;
	pulse.age = 0.f;
	selected->set_global_position(at + Vector3(0, .24f, 0));
	selected->set_color(color);
	selected->set_param(Light3D::PARAM_ENERGY, peak);
	selected->set_param(Light3D::PARAM_RANGE, CLAMP(energy * 2.3f * scale, 2.f, 17.f));
	selected->show();
	return true;
}

void AfterRainEffectLights::advance(float seconds) {
	if (!(seconds > 0.f) || !Math::is_finite(seconds)) {
		return;
	}
	for (int i = 0; i < pool.size(); ++i) {
		Flash &flash = pool.write[i];
		if (flash.age >= flash.life) {
			continue;
		}
		OmniLight3D *light = Object::cast_to<OmniLight3D>(ObjectDB::get_instance(flash.node));
		if (!light || !light->is_visible()) {
			flash.age = flash.life;
			continue;
		}
		flash.age += seconds;
		float t = MIN(1.f, flash.age / flash.life);
		bool fire = flash.life > .5f;
		float decay = 1.f - Math::smoothstep(fire ? .06f : 0.f, 1.f, t);
		light->set_param(Light3D::PARAM_ENERGY, flash.peak * decay * Math::lerp(1.f, .34f, t));
		if (fire) {
			light->set_color(flash.color.lerp(Color::hex(0xfa5521ff), Math::smoothstep(.15f, .84f, t)));
		}
		if (t >= 1.f) {
			light->hide();
		}
	}
}
