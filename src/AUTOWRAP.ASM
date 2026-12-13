; *************************************************
; *  Auto line-wrap – Akazukin Chacha RPG         *
; *  (c)2006 David Santos  –  ca65 port           *
; *************************************************

        Patch WRAP_CODE

        PHP
        REP #$30
        .a16
        .i16

        PHA                     ; save current command (usually space)
        LDA $00
        PHA
        LDA $02
        PHA                     ; save script pointer

        STZ CTR_COL

        LDA $0934               ; blurb type
        TAX
        LDA f:TBLBlurbWidth,X
        AND #$00FF
        STA BLURB_W

        INC $00                 ; advance past current byte

@NextChar:
        LDA [$00]
        AND #$00FF
        INC $00
        CMP #$0080
        BCC @EndOfLine          ; < $80 → end of printable run
        CMP #$00BE
        BEQ @CheckWrap          ; space → check wrap
        INC CTR_COL
        BRA @NextChar

@EndOfLine:
        INC CTR_COL

@CheckWrap:
        LDA CTR_COL
        ADC $0946
        CMP BLURB_W
        BCC @DoNotWrap

.if VFW_ENABLED = 1
        JSR FILL_LINE
.else
        JSR $44F3
.endif

        PLA
        STA $02
        PLA
        STA $00
        PLA
        PLP
        SEC
        RTS

@DoNotWrap:
        PLA
        STA $02
        PLA
        STA $00
        PLA
        PLP
        CLC
        RTS

; ---------------------------------------------------------------------------
; Blurb width table
; ---------------------------------------------------------------------------
TBLBlurbWidth:
        .byte $10, $0A, $08, $08, $08, $10, $10, $10

; ---------------------------------------------------------------------------
; FILL_LINE
; ---------------------------------------------------------------------------
FILL_LINE:
        .a16

@Loop:
        LDA $0946
        CMP #$0010
        BCS @Done

        LDA #$003E
        STA $0942
        JSR $4439
        BRA @Loop

@Done:
        STZ $0946
        STZ MID_CHAR
        STZ MID_COL
        INC $0948
        LDA $0938
        CLC
        ADC #$0080
        STA $0938
        RTS

; ---------------------------------------------------------------------------
; PRE_CLR
; ---------------------------------------------------------------------------
PRE_CLR:
        .a16
        STZ MID_CHAR
        STZ MID_COL
        RTS

        Eop 0
