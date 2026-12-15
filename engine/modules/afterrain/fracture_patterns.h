#pragma once

#include "core/variant/variant.h"

namespace FracturePatterns {
constexpr int COUNT = 12;
#ifdef TOOLS_ENABLED
void bake(Dictionary &data);
#endif
}
