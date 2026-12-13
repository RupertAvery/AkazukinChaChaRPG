;====================================================================
; IPS HiROM Macros - ca65 port
; Original by FH <fh512@yahoo.co.uk>
;====================================================================
; Assemble with:  ca65 --cpu 65816 trans.asm
;
; NOTE ON IPS LENGTH FIELDS
; --------------------------
; ca65 cannot resolve the size of a code block across two separate
; macro invocations (Patch / Eop) the way x816 could with @BEGIN/@END.
; The length word is emitted as a placeholder ($0000).
; Diff the patched ROM against the original with Flips to produce a
; correct IPS file, or fill lengths in with a post-processor.
;====================================================================

IPS_SMCHDR_YES = 1
IPS_SMCHDR_NO  = 0
IPS_OBJ_YES    = 1
IPS_OBJ_NO     = 0

; IPS_SMC_OFFSET must be set by the caller before any Patch invocation:
;   IPS_SMC_OFFSET = $200   when IPS_SMCHDR = IPS_SMCHDR_YES
;   IPS_SMC_OFFSET = $000   when IPS_SMCHDR = IPS_SMCHDR_NO
;
; TRANS.ASM sets this right after including this file (see below).

; ---------------------------------------------------------------------------
; Patch  SNES_ADDR
;
;   ca65 does not allow .if/.define inside a macro body in a way that
;   produces conditional symbol definitions.  The SMC adjustment is
;   therefore handled via the IPS_SMC_OFFSET constant set by the caller,
;   keeping the macro body a pure arithmetic expression with no conditionals.
; ---------------------------------------------------------------------------
.macro Patch addr
    .byte (((addr & $3FFFFF) + IPS_SMC_OFFSET) >> 16) & $FF
    .byte (((addr & $3FFFFF) + IPS_SMC_OFFSET) >>  8) & $FF
    .byte  ((addr & $3FFFFF) + IPS_SMC_OFFSET)         & $FF
    .word $0000         ; length placeholder
    .org addr
.endmacro

; ---------------------------------------------------------------------------
; Eop  0   (no-op — length field is a placeholder)
; ---------------------------------------------------------------------------
.macro Eop dummy
.endmacro

; ---------------------------------------------------------------------------
; IPSOpen  0
; ---------------------------------------------------------------------------
.macro IPSOpen dummy
    .if IPS_OBJ = IPS_OBJ_NO
        .byte "PATCH"
    .endif
.endmacro

; ---------------------------------------------------------------------------
; IPSClose  0
; ---------------------------------------------------------------------------
.macro IPSClose dummy
    .if IPS_OBJ = IPS_OBJ_NO
        .byte "EOF"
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
