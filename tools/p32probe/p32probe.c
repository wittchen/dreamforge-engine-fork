// SPDX-License-Identifier: GPL-3.0-only
/* p32probe.c - does this machine give revenloft-re's 64-bit SDL program (make SDL=1 BITS=64) the low memory it needs?
   It repeats what the program asks for (revenloft-re, files named by path):
   - src/platform/sdl/prog.c (the low arena): an arena of 768 MB by mmap with PROT_READ|PROT_WRITE,
     MAP_PRIVATE|MAP_ANONYMOUS|MAP_32BIT|MAP_NORESERVE;
   - include/p32.h (p32_narrow): every stored address a must satisfy (a >> 31) == 0, that is lie below 0x80000000
     (2 GB); checked for the arena's first and last byte;
   - docs/refactor/bits64-inventory.md ("Low memory"): the program is linked without PIE, so the probe also checks the
     address of a function, a global variable and a literal against the same 2 GB limit.
   Exit 0: everything fits. Exit 1: the arena is not below 2 GB. Exit 2: mmap fails (as prog.c: _exit(2)).
   Exit 3: code or data not below 2 GB (PIE?). Then, for information only, a second try without MAP_32BIT with a
   wished-for address below 2 GB (without MAP_FIXED); it does not change the exit code.
   Build and run on Linux x86-64: gcc -O0 -no-pie -o p32probe p32probe.c && ./p32probe (see docs/tools.md) */
#define _GNU_SOURCE
#include <stdio.h>
#include <stdint.h>
#include <string.h>
#include <sys/mman.h>

#define LOW_ARENA ((size_t)768 << 20)           /* as prog.c */

int global_var = 42;                            /* .data */
static const char literal[] = "literal";        /* .rodata */

static int fits(uintptr_t a) { return (a >> 31) == 0; }  /* as p32_narrow */

static void show(const char *what, uintptr_t a)
{
    printf("  %-28s 0x%016lx  %s\n", what, (unsigned long)a, fits(a) ? "< 2 GB ok" : ">= 2 GB FAILED");
}

int main(void)
{
    int rc = 0;
    printf("Image (no PIE expected):\n");
    show("function main", (uintptr_t)&main);
    show("global variable", (uintptr_t)&global_var);
    show("literal", (uintptr_t)literal);
    if (!fits((uintptr_t)&main) || !fits((uintptr_t)&global_var) || !fits((uintptr_t)literal)) {
        printf("=> code or data do not lie below 2 GB\n");
        rc = 3;
    }

    printf("Try 1: mmap(0, 768 MB, RW, PRIVATE|ANONYMOUS|MAP_32BIT|NORESERVE)\n");
#ifdef MAP_32BIT
    void *p = mmap(0, LOW_ARENA, PROT_READ | PROT_WRITE,
                   MAP_PRIVATE | MAP_ANONYMOUS | MAP_32BIT | MAP_NORESERVE, -1, 0);
    if (p == MAP_FAILED) {
        perror("  mmap MAP_32BIT");
        printf("=> mmap with MAP_32BIT fails (the program stops with exit 2)\n");
        if (!rc) rc = 2;
    } else {
        uintptr_t s = (uintptr_t)p, e = s + LOW_ARENA - 1;
        show("arena start", s);
        show("arena end (last byte)", e);
        /* touch the start and the end: NORESERVE means the pages come only when they are used */
        memset(p, 0xAB, 4096);
        ((volatile unsigned char *)p)[LOW_ARENA - 1] = 0xCD;
        printf("  start and end written: ok\n");
        if (!fits(s) || !fits(e)) {
            printf("=> the arena does not lie wholly below 2 GB\n");
            if (!rc) rc = 1;
        }
        munmap(p, LOW_ARENA);
    }
#else
    printf("  MAP_32BIT is not defined on this platform\n");
    if (!rc) rc = 2;
#endif

    printf("Try 2 (information only): mmap(0x40000000, 768 MB, RW, PRIVATE|ANONYMOUS|NORESERVE), without MAP_32BIT, without MAP_FIXED\n");
    void *q = mmap((void *)0x40000000UL, LOW_ARENA, PROT_READ | PROT_WRITE,
                   MAP_PRIVATE | MAP_ANONYMOUS | MAP_NORESERVE, -1, 0);
    if (q == MAP_FAILED) perror("  mmap wished-for address");
    else {
        show("arena start", (uintptr_t)q);
        show("arena end (last byte)", (uintptr_t)q + LOW_ARENA - 1);
        munmap(q, LOW_ARENA);
    }

    printf(rc ? "RESULT: FAILED (exit %d)\n" : "RESULT: ok, everything below 2 GB (exit 0)\n", rc);
    return rc;
}
