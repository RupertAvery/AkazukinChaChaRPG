; ============================================================================
; TRANS.ASM – Main patch driver for Akazukin Chacha RPG translation
; (c)2006 David Santos  –  ca65 port
;
; Build:
;   ca65 --cpu 65816 -I src -o obj/trans.o src/trans.asm
;   ld65 -C trans.cfg -o patch.ips obj/trans.o [obj/dict.o ...]
;   (or assemble everything into one translation unit via .include)
; ============================================================================

        .p816                   ; tell ca65 we are targeting 65816

        .include "IPS_HI.INC"

; ---------------------------------------------------------------------------
; Build switches
; ---------------------------------------------------------------------------
IPS_SMCHDR  = IPS_SMCHDR_NO
IPS_OBJ     = IPS_OBJ_NO
; IPS_SMC_OFFSET: $200 if SMC header present, $000 otherwise
.if IPS_SMCHDR = IPS_SMCHDR_YES
    IPS_SMC_OFFSET = $200
.else
    IPS_SMC_OFFSET = $000
.endif
VFW_ENABLED = 1

; ---------------------------------------------------------------------------
; Addresses
; ---------------------------------------------------------------------------
; All new code and data goes in the free ($FF) space of bank $C0,
; $C0:BC03-$C0:FEFF.  Nothing here may overlap the script blocks.
DICT_CODE       = $BC10         ; $BC10-$BC79
WRAP_CODE       = $BE00         ; $BE00-$BE90
VFW_CODE        = $C000         ; $C000-$C0D7
FontWidth       = $C100         ; $C100-$C17F
DICT_TBL        = $C180         ; dictionary strings (was $5C600, inside script 3)
WELCOME_MSG_PTR = $C200         ; title-screen strings (was $3E27C, inside script 1)

; RAM variables
MID_COL         = $0A00
MID_CHAR        = $0A02
CTR_COL         = $0A04
BLURB_W         = $0A06

; ---------------------------------------------------------------------------
; Character map  (ASCII → translated encoding, README 5.3)
;
; The source characters are written as numbers: ca65 runs character
; constants such as 'A' through the charmap too, so after the first
; .charmap 'A' would no longer mean $41.
; Byte = $80 + glyph index in the English font.
; ---------------------------------------------------------------------------
        .repeat 26, i
            .charmap $41 + i, $80 + i           ; A-Z  -> $80-$99
        .endrep
        .repeat 26, i
            .charmap $61 + i, $9A + i           ; a-z  -> $9A-$B3
        .endrep
        .repeat 10, i
            .charmap $30 + i, $B4 + i           ; 0-9  -> $B4-$BD
        .endrep

        .charmap $20, $BE       ; space
        .charmap $2E, $C0       ; .
        .charmap $2C, $C1       ; ,
        .charmap $3B, $C2       ; ;
        .charmap $3A, $C3       ; :
        .charmap $21, $C4       ; !
        .charmap $3F, $C6       ; ?
        .charmap $22, $C8       ; "
        .charmap $27, $C9       ; '
        .charmap $7E, $CA       ; ~
        .charmap $40, $CB       ; @
        .charmap $23, $CC       ; #
        .charmap $25, $CD       ; %
        .charmap $5E, $CE       ; ^
        .charmap $26, $CF       ; &
        .charmap $2A, $D0       ; *
        .charmap $2D, $D1       ; -
        .charmap $3D, $D2       ; =
        .charmap $5F, $D3       ; _
        .charmap $2B, $D4       ; +
        .charmap $28, $D6       ; (
        .charmap $29, $D7       ; )
        .charmap $3C, $D8       ; <
        .charmap $3E, $D9       ; >
        .charmap $5B, $DA       ; [
        .charmap $5D, $DB       ; ]
        .charmap $7B, $DC       ; {
        .charmap $7D, $DD       ; }

; ---------------------------------------------------------------------------
; IPS header
; ---------------------------------------------------------------------------
       IPSOpen 0

; ============================================================================
; Patch $3FC7 – PRE_CLR + font offset reset  (VFW only)
; ============================================================================
.if VFW_ENABLED = 1

        Patch $3FC7

        .i8
        .a16

        JSR PRE_CLR
        STZ $0944               ; reset font-set offset [$7E:0944]

        Eop 0

.endif

; ============================================================================
; Patch $3FD9 – Script dispatcher
; ============================================================================
        Patch $3FD9

        .i16
        .a16

        CMP #$0031
        BCS @NotControl
        JMP $4019

@NotControl:
        CMP #$00BE
        BNE @NotSpace
        JSR WRAP_CODE
        BCS $3FFC               ; carry set = wrap occurred: carry on with the text

@NotSpace:
        CMP #$0080
        BCS @NormalChar
        JMP DICT_CODE

@NormalChar:
        CLC
        SBC #$007F
        JMP $40EC               ; must end before $3FFC, where control-code
                                ; handlers return to
        Eop 0
        .assert * <= $3FFC, error, "dispatcher patch overwrites $C0:3FFC"

; ============================================================================
; Patch $42AD / $451F – FILL_LINE calls  (VFW only)
; ============================================================================
.if VFW_ENABLED = 1

        Patch $42AD
        JSR FILL_LINE
        Eop 0

        Patch $451F
        JSR FILL_LINE
        Eop 0

.endif

; ============================================================================
; Patch $4392 / $439B – Font style offsets
; ============================================================================
        Patch $4392
        .a16
        LDA #$0080              ; BOLD font offset
        Eop 0

        Patch $439B
        .a16
        LDA #$0100              ; SMALL font offset
        Eop 0

; ============================================================================
; Patch $4451 – Shorten blit-buffer offset
; ============================================================================
        Patch $4451
        NOP
        Eop 0

; ============================================================================
; Patch $4461 – Main character blit loop
; ============================================================================
        Patch $4461

        .i16
        .a16

        PHP
        REP #$30

        LDA #$0008
        STA $12                 ; row counter = 8

@NextRow:
        LDA MID_COL
        BNE @SkipClear
        LDA #$FFFF
        STA [$06],Y
        STA [$0C],Y

@SkipClear:
        SEP #$20
        .a8
        PHY

        LDA $094A
        BNE @DoVFW
        INY

.if VFW_ENABLED = 1
        .out "VFW code ENABLED"
@DoVFW:
        JSR VFW_CODE

.else
        .out "VFW code DISABLED"
@DoVFW:
        LDA $D50000,X
        STA [$06],Y

        LDA $12
        CMP #$03
        BCC @SkipBottom

        LDA $D50008,X
        STA [$0C],Y

@SkipBottom:
.endif

        PLY
        REP #$20
        .a16
        INX
        INY
        INY
        DEC $12
        BNE @NextRow

.if VFW_ENABLED = 1
        JSR TEST_COL            ; NOTE: original flagged as "buggy, causes crashes"
.endif

        PLP
        RTS

        Eop 0

; ============================================================================
; Patch $44B0 / $44CB – Character byte-size multiplier (14 bytes/char)
; ============================================================================
        Patch $44B0
        .a8
        LDA #$0E
        Eop 0

        Patch $44CB
        .a8
        LDA #$0E
        Eop 0

; ============================================================================
; Patch $44F6 / $44FB – [BREAK] fill: column count and fill character
; ============================================================================
        Patch $44F6
        .a16
        CMP #$0010
        Eop 0

        Patch $44FB
        .a16
        LDA #$003E
        Eop 0

; ============================================================================
; Sub-modules
; ============================================================================
        .include "dict.asm"
        .include "autowrap.asm"
.if VFW_ENABLED = 1
        .include "vfw.asm"
.endif

; ============================================================================
; Patch $158000 – Font data
; ============================================================================
        Patch $158000
.if VFW_ENABLED = 1
        .incbin "rsrc/fontvfw.bin"
.else
        .incbin "rsrc/font8x14.bin"
.endif
        Eop 0

; ============================================================================
; Patch $B397 – Welcome message pointer
; ============================================================================
        Patch $B397
        .i8
        .a16
        LDA #.loword(WELCOME_MSG_PTR)
        LDX #.bankbyte(WELCOME_MSG_PTR) | $C0
        Eop 0

; ============================================================================
; Patch $B529 – Start message pointer
; ============================================================================
        Patch $B529
        .a16
        LDA #.loword(START_MSG_PTR)
        STA $090A
        LDA #.bankbyte(START_MSG_PTR) | $C0
        Eop 0

; ============================================================================
; Patch WELCOME_MSG_PTR – String data
; ============================================================================
        Patch WELCOME_MSG_PTR

        .byte "Which one do you wanna play?", 0

START_MSG_PTR:
        .byte $20, "Press ", $14, "START", $13, " to play!", 0

SAVE_MSG:
        .byte "Wanna Save? Save Don't Save", 0

        Eop 0

; ---------------------------------------------------------------------------
; IPS footer
; ---------------------------------------------------------------------------
        IPSClose 0
