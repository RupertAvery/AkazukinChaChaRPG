; *************************************************
; *  Auto line-wrap code for Akazukin Chacha RPG  *
; *  �2006 David Santos                           *
; *************************************************

		.Patch (WRAP_CODE)	

		.DETECT ON
		.INDEX 16
		.MEM 8

		PHP
		REP #$30
		PHA				; Save the current command (usually a space)
		LDA $00		
		PHA
		LDA $02
		PHA				; Save the current pointer
		STZ CTR_COL			; Zero out my column counter
		LDA $0934			; get blurb type
		TAX				; index into blurb width table
		LDA $C00000 + TBLBlurbWidth,x	; Get the blurb column width
		AND #$00FF			
		STA BLURB_W			; save it
		INC $00				; move to next script code
NextChar:
		LDA [$00]
		AND #$00FF
		INC $00	
		CMP #$0080 			; Check if it's normal text 
		BLT isEndofLine			; 
		CMP #$00BE			; If it's a space
		BEQ CheckWrap			; then we should check how many additional columns we counted
		INC CTR_COL			; Keep counting columns
		BRA NextChar			; and go back for more

isEndofLine	INC CTR_COL			; End of the line, INC one more time before we check for a wrap

CheckWrap:
		LDA CTR_COL
		ADC $0946
		CMP BLURB_W
		BCC DoNotWrap

	.if VFW_ENABLED = 1
		JSR FILL_LINE
	.else
		JSR $44F3
	.endif

		; Check if we should move text to a new blurb ?

		PLA
		STA $02
		PLA
		STA $00
		PLA
		PLP
		SEC
		RTS

DoNotWrap:
		PLA
		STA $02
		PLA
		STA $00
		PLA
		PLP
		CLC
		RTS

		;		  !   !   !       ?
TBLBlurbWidth	.db $10,$0A,$08,$08,$08,$10,$10,$10
;TBLBlurbHeight	.db $03,$03,$02,$02,$01,$03,$04,$03

FILL_LINE:
		.MEM 16
		;PHP
		LDA $0946  
		CMP #$0010 
		BCS +
		LDA #$003E 
		STA $0942  
		JSR $4439  
		BRA FILL_LINE
		
+		STZ $0946  
		STZ MID_CHAR
		STZ MID_COL
		INC $0948  
		LDA $0938  
		CLC
		ADC #$0080
		STA $0938
		;PLP
		RTS 

PRE_CLR:
		.MEM 16
		
		STZ MID_CHAR
		STZ MID_COL
		RTS 

		.Eop (0)
