/* Linux AMD64, GCC/Clang. No libm, no binary64 intermediate.
 * Game.exe 006b2864/6e/72/74 -> 0086fab0; scales 0093f270/280.
 * Build: cc -std=c11 -O2 -Wall -Wextra -Werror -fPIC -shared
 *        -o libopentpi_flyingride_angle.so tools/native/flyingride_angle.c
 */
#include <stdint.h>
#include <string.h>
#if !defined(__linux__) || !defined(__x86_64__)
#error "Only native Linux x86_64 is admitted"
#endif

struct x87_image { _Alignas(16) unsigned char bytes[512]; };

uint32_t flyingride_angle_abi(void) { return 1; }

/* Admission is canonical masked exceptions, PC53 or PC64, any RC.
 * FXSAVE64/FXRSTOR64 preserve the full caller x87 state
 * including 64-bit instruction/data pointers. FNINIT supplies an empty stack.
 * MXCSR is restored unchanged. The original result never escapes through double.
 */
int flyingride_angle(int32_t z, int32_t x, uint32_t scale_address,
                     uint16_t control_word, int32_t *output)
{
    if (!output) return 1;
    if ((control_word & 0xf0ffu) != 0x007fu ||
        ((control_word & 0x0300u) != 0x0200u &&
         (control_word & 0x0300u) != 0x0300u)) return 2;
    double scale;
    if (scale_address == 0x0093f270u) scale = -652.0;
    else if (scale_address == 0x0093f280u) scale = 652.0;
    else return 3;
    struct x87_image saved;
    uint16_t truncation = control_word | 0x0c00u;
    int64_t integer;
    __asm__ volatile (
        "fxsave64 %[saved]\n\t fninit\n\t"
        "fldcw %[cw]\n\t"
        "fildl %[z]\n\t"
        "fildl %[x]\n\t"
        "fpatan\n\t"
        "fmull %[scale]\n\t"
        "fldcw %[trunc]\n\t"
        "fistpll %[integer]\n\t"
        "fxrstor64 %[saved]"
        : [saved] "=m" (saved), [integer] "=m" (integer)
        : [cw] "m" (control_word), [z] "m" (z), [x] "m" (x),
          [scale] "m" (scale), [trunc] "m" (truncation)
        : "memory", "st", "st(1)"
    );
    /* Low EAX bits, not a saturating/direct signed DWORD FISTP. */
    uint32_t low = (uint32_t)(uint64_t)integer;
    memcpy(output, &low, sizeof low);
    return 0;
}

/* Test diagnostic (admitted words only): seed seven occupied stack entries,
 * sticky masked-invalid status, and a CW different from the requested CW.
 * Compare x87 + MXCSR bytes 0..159 of FXSAVE64 (not caller-saved XMM regs),
 * then restore the diagnostic caller as well. Return 1 iff bit-identical.
 */
int flyingride_angle_restore_probe(uint16_t control_word)
{
    if ((control_word & 0xf0ffu) != 0x007fu || !(control_word & 0x0200u)) return 0;
    struct full_x87_image { _Alignas(16) unsigned char bytes[512]; };
    struct full_x87_image outer, before = {{0}}, after = {{0}};
    uint16_t ambient_word = control_word ^ 0x0500u;
    int32_t output = 0;
    __asm__ volatile (
        "fxsave64 %[outer]\n\t fninit\n\t"
        "fldcw %[cw]\n\t"
        "fldz\n\t fldz\n\t fdivp\n\t fldpi\n\t"
        "fld1\n\t fld1\n\t fld1\n\t fld1\n\t fld1\n\t"
        "fxsave64 %[before]"
        : [outer] "=m" (outer), [before] "+m" (before)
        : [cw] "m" (ambient_word)
        : "memory", "st", "st(1)", "st(2)", "st(3)", "st(4)", "st(5)", "st(6)"
    );
    int status = flyingride_angle(-2147483647, -2147483647, 0x0093f270u,
                                  control_word, &output);
    __asm__ volatile (
        "fxsave64 %[after]\n\t fxrstor64 %[outer]"
        : [after] "+m" (after)
        : [outer] "m" (outer)
        : "memory", "st", "st(1)", "st(2)"
    );
    return status == 0 && output == 1536 && memcmp(&before, &after, 160) == 0;
}
