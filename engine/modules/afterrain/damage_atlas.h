#pragma once

#include "core/io/image.h"

// Shared layout for damage.gdshaderinc. No work on the scene tree.
struct DamageAtlas {
	static constexpr int SIDE = 128;
	static constexpr int LIMIT = 128;
	struct Site {
		Vector3 position;
		Vector3 normal;
		int kind = 0;
		int64_t region = 0;
		float strain = 0;
		float radius = 0;
	};
	static Ref<Image> encode(Ref<Image> field, const Site *sites, int count);
};
