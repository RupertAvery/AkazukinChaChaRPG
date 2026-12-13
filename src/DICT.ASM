; ****************************************************
; *  Dictionary lookup – Akazukin Chacha RPG         *
; *  (c)2006 David Santos  –  ca65 port              *
; ****************************************************

        Patch DICT_CODE

        .a16
        .i16

        PHX
        CLC
        SBC #$0030
        ASL A
        ASL A
        TAX

        LDA $00
        PHA
        LDA $02
        PHA

        LDA f:TBLDCT,X
        STA $00
        LDA f:TBLDCT+2,X
        STA $02

        JSR WRAP_CODE

@NextCode:
        LDA [$00]
        AND #$00FF
        INC $00
        CMP #$0000
        BEQ @Resume

        SBC #$0080
        CLC
        ADC $0944
        STA $0942
        JSR $4439
        BRA @NextCode

@Resume:
        PLA
        STA $02
        PLA
        STA $00
        PLX
        JMP $3FCD

; ---------------------------------------------------------------------------
; Dictionary pointer table  (4 bytes per entry: 3-byte far addr + pad $00)
; ---------------------------------------------------------------------------
TBLDCT:
        .faraddr _CHACHA_ + $C00000
        .byte $00
        .faraddr _SHIINE_ + $C00000
        .byte $00
        .faraddr _RIIYA_  + $C00000
        .byte $00
        .faraddr _SERAVI_ + $C00000
        .byte $00
        .faraddr _TAB_    + $C00000
        .byte $00
        .faraddr _GREATM_ + $C00000
        .byte $00
        .faraddr _POPNTA_ + $C00000
        .byte $00
        .faraddr _NIPOPO_ + $C00000
        .byte $00
        .faraddr _HOORI_  + $C00000
        .byte $00
        .faraddr _ROORI_  + $C00000
        .byte $00

        Eop 0

; ---------------------------------------------------------------------------
; Dictionary string data
; ---------------------------------------------------------------------------
        Patch DICT_TBL

_CHACHA_:   .byte "Chacha",       $00
_SHIINE_:   .byte "Shiine",       $00
_RIIYA_:    .byte "Riiya",        $00
_SERAVI_:   .byte "Seravi",       $00
_TAB_:      .byte "    ",         $00
_GREATM_:   .byte "Great Mother", $00
_POPNTA_:   .byte "Poponta",      $00
_NIPOPO_:   .byte "Nipopo",       $00
_HOORI_:    .byte "Holy",         $00
_ROORI_:    .byte "Roly",         $00

        Eop 0
