// SPDX-License-Identifier: GPL-3.0-only
// Reference hashes of the OPL core from ymfm itself (tools/ymfm_ref/README.md): renders the register scripts of
// dotnet/DreamForge.Tests/Audio/OplChipTests.cs (as text, opl-scripts.txt) on ymfm's ym3812 / ymf262 behind
// revenloft-re's wrapper logic of src/platform/audio/pfa_opl.cpp, written out here, and prints one line per script:
// its name and the FNV-1a 64 hash over the 16-bit samples, low byte first, left then right. Register -1 means reset.
// ymfm itself is not part of this repository; it is compiled from revenloft-re's unchanged copy in a local folder.
#include <cstdio>
#include <cstdint>
#include <vector>
#include "ymfm_opl.h"

struct quiet_interface : ymfm::ymfm_interface {};           // the defaults: no timers, no busy flag, no IRQ (pfa_opl.cpp)

static uint64_t fnv(uint64_t h, int16_t s)
{
    h = (h ^ (uint8_t)(s & 0xff)) * 0x100000001b3ull;
    h = (h ^ (uint8_t)((uint16_t)s >> 8)) * 0x100000001b3ull;
    return h;
}

int main(int argc, char **argv)
{
    if (argc < 2) { fprintf(stderr, "usage: %s opl-scripts.txt\n", argv[0]); return 2; }
    FILE *f = fopen(argv[1], "r");
    if (!f) { perror(argv[1]); return 2; }
    char name[128]; int rev, samples, count;
    while (fscanf(f, " script %127s %d %d %d", name, &rev, &samples, &count) == 4) {
        std::vector<int> at(count), reg(count), val(count);
        for (int i = 0; i < count; i++)
            if (fscanf(f, "%d %d %d", &at[i], &reg[i], &val[i]) != 3) { fprintf(stderr, "%s: bad write %d\n", name, i); return 2; }
        quiet_interface intf;
        ymfm::ym3812 *c2 = rev == 2 ? new ymfm::ym3812(intf) : nullptr;
        ymfm::ymf262 *c3 = rev == 3 ? new ymfm::ymf262(intf) : nullptr;
        if (c3) c3->reset(); else c2->reset();                         // pfa_opl_create resets the chip
        uint64_t h = 0xcbf29ce484222325ull; int next = 0;
        for (int s = 0; s < samples; s++) {
            for (; next < count && at[next] == s; next++) {             // pfa_opl_write
                if (reg[next] < 0) { if (c3) c3->reset(); else c2->reset(); continue; }
                unsigned r = (unsigned)reg[next], v = (unsigned)val[next];
                if (c3) {
                    if (r & 0x100) c3->write_address_hi((uint8_t)r); else c3->write_address((uint8_t)r);
                    c3->write_data((uint8_t)v);
                } else if (!(r & 0x100)) {                              // no second register array on an OPL2
                    c2->write_address((uint8_t)r);
                    c2->write_data((uint8_t)v);
                }
            }
            int32_t l, rr;                                              // pfa_opl_sample
            if (c3) { ymfm::ymf262::output_data o; c3->generate(&o, 1); l = o.data[0] / 2; rr = o.data[1] / 2; }
            else { ymfm::ym3812::output_data o; c2->generate(&o, 1); l = rr = o.data[0]; }
            h = fnv(h, (int16_t)l);
            h = fnv(h, (int16_t)rr);
        }
        printf("%s %016llx\n", name, (unsigned long long)h);
        delete c2;
        delete c3;
    }
    fclose(f);
    return 0;
}
