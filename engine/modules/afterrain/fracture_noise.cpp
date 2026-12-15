#ifdef TOOLS_ENABLED
#include "fracture_noise.h"

namespace {
float lattice(int x, int y, uint32_t seed) {
	uint32_t h = uint32_t(x) * 0x9e3779b9u ^ uint32_t(y) * 0x85ebca6bu ^ seed * 0xc2b2ae35u;
	h ^= h >> 16;
	h *= 0x7feb352du;
	h ^= h >> 15;
	h *= 0x846ca68bu;
	h ^= h >> 16;
	return float(h & 65535) * (2.f / 65535.f) - 1.f;
}

float noise(Vector2 p, uint32_t seed) {
	const int x = int(Math::floor(p.x)), y = int(Math::floor(p.y));
	Vector2 t = p - Vector2(x, y);
	t = t * t * (Vector2(3, 3) - t * 2.f);
	return Math::lerp(Math::lerp(lattice(x,y,seed), lattice(x+1,y,seed), t.x),
			Math::lerp(lattice(x,y+1,seed), lattice(x+1,y+1,seed), t.x), t.y);
}

Vector2 warp(Vector2 p, int k) {
	// Vanish at the perimeter so that its angular order is unchanged.
	float radius = 2.f * MAX(Math::abs(p.x), Math::abs(p.y));
	float fade = 1.f - radius * radius;
	Vector2 broad(noise(p*4.6f,k), noise(p*4.6f,k+1));
	Vector2 chips(noise(p*14.f,k+2), noise(p*14.f,k+3));
	Vector2 grit(noise(p*32.f,k+4), noise(p*32.f,k+5));
	return p + fade * (broad * .031f + chips * .009f + grit * .003f);
}
}

// Move the perimeter inwards along rays. Each layer has a related but
// distinct contour, so the break is neither a planar cut nor an extrusion.
FractureNoise::Sample FractureNoise::sample(Vector2 point, int pattern) {
	const int k = pattern * 19 + 301;
	const Vector2 p = warp(point,k);
	const float radius = 2.f * MAX(Math::abs(p.x), Math::abs(p.y));
	const Vector2 ray = p / MAX(radius, .001f);
	const float corner = 2.f * MIN(Math::abs(ray.x), Math::abs(ray.y));
	const float spall = noise(ray*3.2f,k+6)*.058f + noise(ray*8.3f,k+7)*.04f +
			noise(ray*19.f,k+8)*.022f + noise(ray*41.f,k+9)*.014f;
	const float inset = CLAMP(.081f + .119f * corner*corner*corner*corner + spall,.018f,.237f);
	const float grit = noise(p*31.f,k+10);
	const float shelf = noise(p*11.f,k+11);
	const float depth = 2.f * Math::sqrt(radius) * inset;
	Sample out;
	out.face = p * (1.f - depth);
	out.middle = p * (1.f - depth * .83f + .024f * radius * noise(ray*11.f,k+11));
	out.back = p * (1.f - depth * .96f - .045f * radius * noise(ray*7.3f,k+12));
	out.split = .21f * grit + .105f * shelf;
	out.shade = .78f + .17f * grit + .09f * shelf;
	return out;
}
#endif
