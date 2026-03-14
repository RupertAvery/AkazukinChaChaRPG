; ****************************************************
; *  Dictionary lookup code for Akazukin Chacha RPG  *
; *  �2006 David Santos                              *
; ****************************************************

		.Patch (DICT_CODE)	
		.DETECT ON
		.INDEX 16
		.MEM 16
		PHX                     ; Save X
		CLC                     ; 
		SBC #$0030              ; move code from 31 to 00 to make it a useful index
		ASL A                   ; 
		ASL A                   ; Multiply by 4 (4 bytes per table entry)
		TAX                     ; now it's an index into our table
		LDA $00     
		PHA                     ; save the current script pointer low address
		LDA $02    		; and high address
		PHA
		LDA $C00000+TBLDCT,x
		STA $00    		; get address of the dictionary entry 
		LDA $C00000+TBLDCT+2,x	; and make it the current script pointer
		STA $02    		 
		
		JSR WRAP_CODE		; are we up for a line wrap?

NextCode:
		LDA [$00]  		; Get the script code pointed to by the address
		AND #$00FF              ; we're 16-bit, so filter out the high byte
		INC $00    		; move pointer
		CMP #$0000              ; $00 marks end of dictionary entry
		BEQ Resume		  
                    
		SBC #$0080              ; subtract $80 
		CLC                     
		ADC $0944  		; add offset to alternate font sets
		STA $0942  		; 
		JSR $4439  		; go print out one character
		BRA NextCode		; now do the next one

Resume:
		PLA                      
		STA $02    		   ; restore the old script pointer 
		PLA                     
		STA $00       
		PLX                     ; restore x
		JMP $3FCD  		; go back for the rest of the script

		; Dictionary starts at 
TBLDCT:
		.dl _CHACHA_ + $C00000		; $31
		.db $00
		.dl _SHIINE_ + $C00000
		.db $00
		.dl _RIIYA_ + $C00000
		.db $00
		.dl _SERAVI_ + $C00000
		.db $00
		.dl _TAB_ + $C00000
		.db $00
		.dl _GREATM_ + $C00000
		.db $00
		.dl _POPNTA_ + $C00000
		.db $00
		.dl _NIPOPO_ + $C00000
		.db $00
		.dl _HOORI_ + $C00000
		.db $00
		.dl _ROORI_ + $C00000
		.db $00

		.Eop (0)
		
		; Basic dictionary entries
		
		.Patch (DICT_TBL)	

_CHACHA_	.asc "Chacha"
		.db $00
_SHIINE_	.asc "Shiine"
		.db $00
_RIIYA_		.asc "Riiya"
		.db $00
_SERAVI_	.asc "Seravi"
		.db $00
_TAB_	.asc "    "
		.db $00
_GREATM_	.asc "Great Mother"
		.db $00
_POPNTA_	.asc "Poponta"
		.db $00
_NIPOPO_	.asc "Nipopo"
		.db $00
_HOORI_		.asc "Holy"
		.db $00
_ROORI_		.asc "Roly"
		.db $00

		.Eop (0)
