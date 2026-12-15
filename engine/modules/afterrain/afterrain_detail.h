#pragma once

#include "core/object/ref_counted.h"
#include "core/io/image.h"
#include "scene/resources/mesh.h"

// One forest call per district. Only arrays cross the worker boundary.
class AfterRainDetail : public RefCounted {
	GDCLASS(AfterRainDetail, RefCounted);
protected:
	static void _bind_methods();

public:
	Array forest(const Array &p_cells) const;
	Ref<ArrayMesh> sprig() const;
	Ref<Image> ground_contacts(const PackedVector4Array &p_shapes) const;
	Ref<ArrayMesh> prop(const Array &p_surface, const PackedInt32Array &p_boxes, const PackedInt32Array &p_reduced) const;
};
