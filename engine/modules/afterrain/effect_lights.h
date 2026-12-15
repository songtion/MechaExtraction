#pragma once

#include "core/object/ref_counted.h"

class AfterRainEffectLights : public RefCounted {
	GDCLASS(AfterRainEffectLights, RefCounted);
	struct Flash {
		ObjectID node;
		Color color;
		float peak = 0.f;
		float life = 0.f;
		float age = 0.f;
	};
	Vector<Flash> pool;

protected:
	static void _bind_methods();

public:
	void bind_lights(const Array &lights);
	bool pulse(Vector3 at, Color color, float energy, float scale, float duration);
	void advance(float seconds);
};
