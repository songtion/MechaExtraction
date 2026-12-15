#pragma once

#ifdef TOOLS_ENABLED
#include "core/math/vector2.h"

namespace FractureNoise {
// A point in the original panel maps to the same seam on both shards.
struct Sample {
	Vector2 face, middle, back;
	float split, shade;
};
Sample sample(Vector2 p, int pattern);
}
#endif
