#pragma once

#include "core/variant/variant.h"

// One repeatable floor module. Box coordinates are fractions of the bay
// span, with independent offsets for wall and deck gauges in metres.
namespace WallSection {
constexpr int VERSION = 7;
constexpr int COUNTS[] = { 1, 3, 5, 7, 9, 13, 17, 25, 33, 49, 129, 2 };
constexpr int N = sizeof(COUNTS) / sizeof(int);
struct Cell {
	Vector3 low, high, inset_low, inset_high;
	int zones;
	int seat; // Deck slot relative to this floor. -1 for solids and decks.
};
struct Library {
	Vector<Cell> layouts[2 * N * N];
	bool load(const Dictionary &data);
	const Vector<Cell> &select(Vector3 size, bool office) const;
};
#ifdef TOOLS_ENABLED
Dictionary bake();
#endif
}
