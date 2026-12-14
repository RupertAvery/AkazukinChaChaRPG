;====================================================================
; IPS HiROM Macros - ca65 port
; Original by FH <fh512@yahoo.co.uk>
;====================================================================
; Assemble with:  ca65 --cpu 65816 trans.asm
;
; Each Patch ... Eop pair becomes one IPS record:
;
;   Patch addr    3-byte file offset (big-endian), 2-byte length, then
;                 .org addr so labels get their SNES addresses
;   ...code...
;   Eop 0         marks the end; the length is the distance between the
;                 two labels the macros define, resolved by ca65 at the
;                 end of assembly
;
; The labels are numbered with IPS_RECORD (__ips_beg0/__ips_end0, ...), so
; every Patch must be closed by an Eop before the next Patch.
;
; The IPS magic strings are written as numbers, not "PATCH"/"EOF":
; TRANS.ASM's .charmap would otherwise translate them.
;====================================================================

IPS_SMCHDR_YES = 1
IPS_SMCHDR_NO  = 0
IPS_OBJ_YES    = 1
IPS_OBJ_NO     = 0

; IPS_SMC_OFFSET must be set by the caller before any Patch invocation:
;   IPS_SMC_OFFSET = $200   when IPS_SMCHDR = IPS_SMCHDR_YES
;   IPS_SMC_OFFSET = $000   when IPS_SMCHDR = IPS_SMCHDR_NO
;
; TRANS.ASM sets this right after including this file.

IPS_RECORD .set 0

; ---------------------------------------------------------------------------
; Patch  SNES_ADDR
; ---------------------------------------------------------------------------
.macro Patch addr
    .byte (((addr & $3FFFFF) + IPS_SMC_OFFSET) >> 16) & $FF
    .byte (((addr & $3FFFFF) + IPS_SMC_OFFSET) >>  8) & $FF
    .byte  ((addr & $3FFFFF) + IPS_SMC_OFFSET)         & $FF
    .byte >(.ident(.sprintf("__ips_end%d", IPS_RECORD)) - .ident(.sprintf("__ips_beg%d", IPS_RECORD)))
    .byte <(.ident(.sprintf("__ips_end%d", IPS_RECORD)) - .ident(.sprintf("__ips_beg%d", IPS_RECORD)))
    .org addr
.ident(.sprintf("__ips_beg%d", IPS_RECORD)):
.endmacro

; ---------------------------------------------------------------------------
; Eop  0   ends the record opened by Patch
; ---------------------------------------------------------------------------
.macro Eop dummy
.ident(.sprintf("__ips_end%d", IPS_RECORD)):
    .assert .ident(.sprintf("__ips_end%d", IPS_RECORD)) - .ident(.sprintf("__ips_beg%d", IPS_RECORD)) > 0, error, "empty IPS record"
    .assert .ident(.sprintf("__ips_end%d", IPS_RECORD)) - .ident(.sprintf("__ips_beg%d", IPS_RECORD)) <= $FFFF, error, "IPS record longer than $FFFF bytes"
    IPS_RECORD .set IPS_RECORD + 1
.endmacro

; ---------------------------------------------------------------------------
; IPSOpen  0
; ---------------------------------------------------------------------------
.macro IPSOpen dummy
    .if IPS_OBJ = IPS_OBJ_NO
        .byte $50, $41, $54, $43, $48       ; "PATCH"
    .endif
.endmacro

; ---------------------------------------------------------------------------
; IPSClose  0
; ---------------------------------------------------------------------------
.macro IPSClose dummy
    .if IPS_OBJ = IPS_OBJ_NO
        .byte $45, $4F, $46                 ; "EOF"
    .endif
.endmacro

; ---------------------------------------------------------------------------
; RLE  ADDR, NO_OF_BYTES, VALUE
; ---------------------------------------------------------------------------
.macro RLE addr, no_of_bytes, value
    .byte ((addr >> 16) & $FF)
    .byte ((addr >>  8) & $FF)
    .byte  (addr        & $FF)
    .word $0000
    .byte ((no_of_bytes >> 8) & $FF)
    .byte  (no_of_bytes       & $FF)
    .byte value
.endmacro

; ---------------------------------------------------------------------------
; COLWRD / TLPCOL
; ---------------------------------------------------------------------------
.macro COLWRD blue, green, red
    .word ((blue * 1024) + (green * 32) + red)
.endmacro

.macro TLPCOL red, green, blue
    COLWRD (blue / 8), (green / 8), (red / 8)
.endmacro
