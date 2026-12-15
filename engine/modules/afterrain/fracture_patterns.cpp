#ifdef TOOLS_ENABLED
#include "fracture_patterns.h"
#include "fracture_noise.h"
#include "core/math/geometry_2d.h"
#include "scene/resources/mesh.h"

namespace {
// Clip the unit panel to a Voronoi cell. Each bisector belongs to
// two cells. Area fractions preserve the mass of the original panel.
Vector<Vector2> clip(const Vector<Vector2> &poly, Vector2 mid, Vector2 normal) {
	Vector<Vector2> result;
	Vector2 a = poly[poly.size()-1];
	float da = normal.dot(a - mid);
	for (const Vector2 &b : poly) {
		float db = normal.dot(b - mid);
		if ((da < 0) != (db < 0)) {
			result.push_back(a.lerp(b, da / (da - db)));
		}
		if (db < 0) {
			result.push_back(b);
		}
		da = db;
		a = b;
	}
	return result;
}

struct Surface {
	PackedVector3Array vertices, normals;
	PackedVector2Array uv;
	PackedColorArray colors;
	PackedFloat32Array tangents;

	void tri(Vector3 a, Vector3 b, Vector3 c, Vector2 center, float shade) {
		Vector3 n = (c-a).cross(b-a).normalized();
		Vector3 t = Math::abs(n.x) > .95f ? Vector3(0, 1, 0) : Vector3(1, 0, 0);
		t = (t - n * t.dot(n)).normalized();
		for (Vector3 p : { a, b, c }) {
			vertices.push_back(p);
			normals.push_back(n);
			uv.push_back(Vector2(.5f + p.x + center.x, .5f - p.y - center.y));
			colors.push_back(Color(shade, shade, shade));
			for (float f : { t.x, t.y, t.z, -1.f }) {
				tangents.push_back(f);
			}
		}
	}

	Array arrays() const {
		Array a;
		a.resize(Mesh::ARRAY_MAX);
		a[Mesh::ARRAY_VERTEX] = vertices;
		a[Mesh::ARRAY_NORMAL] = normals;
		a[Mesh::ARRAY_TEX_UV] = uv;
		a[Mesh::ARRAY_COLOR] = colors;
		a[Mesh::ARRAY_TANGENT] = tangents;
		return a;
	}
};

struct EdgePoint {
	Vector2 raw;
	Vector3 front, ridge, back;
	float shade;
};

struct Border {
	Surface lip;
	PackedColorArray radii;
	Border() {
		radii.resize(256);
		radii.fill(Color(0,0,0,0));
	}

	void segment(const EdgePoint &a, const EdgePoint &b) {
		// Project the exact front edge into four radial lookup tables. The
		// old facade batch and the exposed rock then share one silhouette.
		const Vector2 mid = (a.raw+b.raw)*.5f;
		const int axis = Math::abs(mid.x) > Math::abs(mid.y) ? 0 : 1;
		if (Math::abs(mid[axis]) < .499999f) {
			return;
		}
		const int channel = axis == 0 ? (mid.x < 0 ? 3 : 1) : (mid.y < 0 ? 0 : 2);
		const float first = (a.raw[1-axis]+.5f) * 255.f;
		const float last = (b.raw[1-axis]+.5f) * 255.f;
		const float ra = Math::abs(a.front[axis])*2.f;
		const float rb = Math::abs(b.front[axis])*2.f;
		for (int i = int(Math::ceil(MIN(first,last))); i <= int(Math::floor(MAX(first,last))); ++i) {
			float t = (i-first)/(last-first);
			radii.write[i][channel] = 1.f / Math::lerp(1.f/ra,1.f/rb,t);
		}

		// The strip behind the facade closes the gap down to the back face.
		// Reuse the same diagonal across the mating triangle pair.
		auto edge = [](Vector2 p, float z) { return Vector3(p.x * 1.006f,p.y * 1.006f,z); };
		const Vector2 origin;
		Vector3 outer_a = edge(a.raw,.478f), outer_b = edge(b.raw,.478f);
		lip.tri(outer_a,outer_b,b.front,origin,.72f);
		lip.tri(outer_a,b.front,a.front,origin,.81f);
		lip.tri(a.front,b.front,b.ridge,origin,a.shade);
		lip.tri(a.front,b.ridge,a.ridge,origin,b.shade);
		lip.tri(a.ridge,b.ridge,b.back,origin,a.shade*.76f);
		lip.tri(a.ridge,b.back,a.back,origin,b.shade*.76f);
		outer_a = edge(a.raw,-.495f);
		outer_b = edge(b.raw,-.495f);
		lip.tri(a.back,b.back,outer_b,origin,.59f);
		lip.tri(a.back,outer_b,outer_a,origin,.64f);
	}
};

Vector<EdgePoint> trace(const Vector<Vector2> &poly, int pattern, float gain) {
	Vector<EdgePoint> path;
	for (int i = 0; i < poly.size(); ++i) {
		// Quantize the Voronoi endpoints once, then evaluate either
		// direction in exactly the same order even on a shared bisector.
		auto snap = [](Vector2 p) { return (p * 65536.f).round() / 65536.f; };
		Vector2 a = snap(poly[i]), b = snap(poly[(i+1)%poly.size()]);
		if (a == b) {
			continue;
		}
		bool flip = b < a;
		if (flip) {
			SWAP(a,b);
		}
		int steps = MAX(1,int(Math::ceil(a.distance_to(b)*46.f)));
		for (int j = 0; j < steps; ++j) {
			Vector2 p = a.lerp(b,float(flip ? steps-j : j)/steps);
			auto s = FractureNoise::sample(p,pattern);
			s.face = p.lerp(s.face,gain);
			s.middle = p.lerp(s.middle,gain);
			s.back = p.lerp(s.back,gain);
			path.push_back({p, Vector3(s.face.x,s.face.y,.5f), Vector3(s.middle.x,s.middle.y,s.split),
					Vector3(s.back.x,s.back.y,-.5f),s.shade});
		}
	}
	return path;
}

Dictionary plate(const Vector<Vector2> &poly, int pattern, Border &border, float gain) {
	// Keep the unbroken cell's mass and moment. The material lost along
	// the edge is visual spall and must not kick the assembly sideways.
	Vector2 center;
	float area = 0;
	int count = poly.size();
	for (int i = 0; i < count; ++i) {
		Vector2 a = poly[i], b = poly[(i+1)%count];
		float w = a.cross(b);
		center += (a+b)*w;
		area += w * .5f;
	}
	center /= area * 6.f;
	const Vector<EdgePoint> path = trace(poly,pattern,gain);
	Vector<Vector2> front, back;
	for (const EdgePoint &p : path) {
		front.push_back(Vector2(p.front.x,p.front.y));
		back.push_back(Vector2(p.back.x,p.back.y));
	}

	// The Voronoi planes are the load-bearing proxy. Never feed the
	// high-frequency relief into the contact solver: the two sides of
	// a broken joint must not produce independent opposing support faces.
	PackedVector3Array hull;
	for (const Vector2 &v : poly) {
		const Vector2 h = (v-center)*.994f;
		hull.push_back(Vector3(h.x,h.y,.5f));
		hull.push_back(Vector3(h.x,h.y,-.5f));
	}

	Surface rock, skin;
	// A concave edge cannot be closed safely with a triangle fan.
	const Vector3 pivot(center.x,center.y,0);
	for (int side = 0; side < 2; ++side) {
		const Vector<Vector2> &cap = side == 0 ? front : back;
		const Vector<int> indices = Geometry2D::triangulate_polygon(cap);
		if (indices.size() != 3*(cap.size()-2)) {
			return Dictionary();
		}
		for (int i = 0; i < indices.size(); i+=3) {
			auto vertex = [&](int n) { return Vector3(cap[n].x-center.x,cap[n].y-center.y,0); };
			Vector3 a = vertex(indices[i]), b = vertex(indices[i+1]), c = vertex(indices[i+2]);
			const Vector3 half(0,0,.5f);
			if (side == 0) {
				rock.tri(a+half,c+half,b+half,center,1.f);
				skin.tri(a,c,b,center,1.f);
			} else {
				rock.tri(a-half,b-half,c-half,center,.84f);
			}
		}
	}
	for (int i = 0; i < path.size(); ++i) {
		const EdgePoint &a = path[i], &b = path[(i+1)%path.size()];
		border.segment(a,b);
		auto strip = [&](Vector3 u, Vector3 v, Vector3 w, Vector3 x) {
			if (a.raw < b.raw || (a.raw.x == b.raw.x && Math::abs(a.raw.x) == .5f) || (a.raw.y == b.raw.y && Math::abs(a.raw.y) == .5f)) {
				rock.tri(u-pivot,v-pivot,w-pivot,center,a.shade);
				rock.tri(u-pivot,w-pivot,x-pivot,center,b.shade);
			} else {
				rock.tri(u-pivot,v-pivot,x-pivot,center,a.shade);
				rock.tri(v-pivot,w-pivot,x-pivot,center,b.shade);
			}
		};
		strip(a.front,b.front,b.ridge,a.ridge);
		strip(a.ridge,b.ridge,b.back,a.back);
	}
	Dictionary shard;
	shard["mesh"] = rock.arrays();
	shard["skin"] = skin.arrays();
	shard["center"] = Vector3(center.x, center.y, 0);
	shard["fraction"] = area;
	shard["hull"] = hull;
	return shard;
}
}

void FracturePatterns::bake(Dictionary &data) {
	Array library, rims;
	PackedColorArray contours;
	for (int k = 0; k < COUNT; ++k) {
		// Two independent edge treatments per stable support layout.
		const int layout = k % 6;
		Vector<Vector2> sites;
		for (int i = 0; i < 3 + k % 3; ++i) {
			float angle = 6.2831853f * i / (3 + k % 3) + .83f * layout + .22f * Math::cos(13.13f * i);
			float r = .29f + .12f * Math::sin(31.16f * i + 1.3f * layout);
			sites.push_back(Vector2(Math::cos(angle), Math::sin(angle)) * r);
		}
		Vector<Vector<Vector2>> cells;
		for (int i = 0; i < sites.size(); ++i) {
			Vector<Vector2> poly;
			for (Vector2 v : { Vector2(-.5f,-.5f), Vector2(.5f,-.5f), Vector2(.5f,.5f), Vector2(-.5f,.5f) }) {
				poly.push_back(v);
			}
			for (int j = 0; j < sites.size(); ++j) {
				if (i != j) {
					poly = clip(poly, (sites[i]+sites[j])*.5f, sites[j]-sites[i]);
				}
			}
			cells.push_back(poly);
		}
		// A narrow corner can fold over if the spall exceeds the local
		// thickness. Reduce displacement for the entire profile together,
		// never just one of two matching sides of a fracture.
		for (float gain : {1.f, .85f, .7f, .55f, .4f}) {
			Border border;
			Array pieces;
			for (const Vector<Vector2> &cell : cells) {
				Dictionary piece = plate(cell,k,border,gain);
				if (piece.is_empty()) {
					break;
				}
				pieces.push_back(piece);
			}
			if (pieces.size() == cells.size()) {
				library.push_back(pieces);
				rims.push_back(border.lip.arrays());
				contours.append_array(border.radii);
				break;
			}
		}
		ERR_FAIL_COND_MSG(library.size() != k+1,vformat("Invalid fracture profile %d",k));
	}
	data["fractures"] = library;
	data["rims"] = rims;
	data["contours"] = contours;
}
#endif
