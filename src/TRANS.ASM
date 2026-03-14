		.INCSRC "IPS_HI.INC"		; Patching Macros for HiROM.
		IPS_SMCHDR = IPS_SMCHDR_NO	; Either 'IPS_SMCHDR_YES' or 'IPS_SMCHDR_NO'.
		IPS_OBJ	   = IPS_OBJ_NO		; Either 'IPS_OBJ_YES' or 'IPS_OBJ_NO'.
		.IPSOpen (0)		; Open IPS Output File.

		VFW_ENABLED = 1

		DICT_TBL  = $5C600 

		DICT_CODE = $BC10
		WRAP_CODE = $BE00
		VFW_CODE  = $C000
		FontWidth = $C100

		WELCOME_MSG_PTR = $3E27C	
		; START_MSG_PTR = $3E296
		MID_COL   = $0A00
		MID_CHAR  = $0A02
		CTR_COL	  = $0A04		
		BLURB_W   = $0A06		

		.asctable
"A".."Z"	=	$80
"a".."z"	=	$80 + 26
"0".."9"	=	$80 + 26 + 26 
32		=	$BE
33		=	$C5	; !
63		=	$C6	; ?
44		=	$C2	; ,
46		=	$C1	; .	
		.end
	
		; ************************************ 
		; * Patch for script processing code *
		; ************************************ 

	.if VFW_ENABLED = 1
		.Patch ($3FC7)	
		.DETECT ON
		.INDEX 8
		.MEM 16

		JSR PRE_CLR		

		STZ $0944  [$7E:0944]	

		.Eop (0)
	.endif
	
		.Patch ($3FD9)	
		.DETECT ON
		.INDEX 16
		.MEM 16

		; Command set
		CMP #$0031		
		BGE +   
		JMP $4019  

+		CMP #$00BE		
		BNE +
		JSR WRAP_CODE
		BCS $3FFC
		
		; Dictionary set
+		CMP #$0080		
		BGE +
		JMP DICT_CODE  

		; Normal text?
+		CLC
		SBC #$007F
		JMP $40EC  

		.Eop (0)

		; ******************************* 
		; * Patch for text display code *
		; ******************************* 

	.if VFW_ENABLED = 1

		.Patch ($42AD)		; patch to new clear line code during [break]	
		JSR FILL_LINE
		.Eop (0)

		.Patch ($451F)		; patch to new clear line code during [end]
		JSR FILL_LINE
		.Eop (0)
		
	.endif

		.Patch ($4392)
		.MEM 16	
		LDA #$0080		; new offset for BOLD fonts
		.Eop (0)

		.Patch ($439B)
		.MEM 16	
		LDA #$0100		; new offset for SMALL fonts
		.Eop (0)

		.Patch ($4451)	
		NOP			; shorten the offset to RAM where the text will be blitted
		.Eop (0)

		.Patch ($4461)		; draws text into RAM before being DMA'd to video RAM
		.DETECT ON
		.INDEX 16
		.MEM 16

		PHP			
		REP #$30			
		LDA #$0008		
		STA $12  		

NextRow	:	

		LDA MID_COL    		; check subcolumn
		BNE +
		LDA #$FFFF	
		STA [$06],y		 
		STA [$0C],y		 

+		
		SEP #$20		; 8-bit M
		PHY

		LDA $094A	
		BNE +
		INY
					; write two rows simultaneously to provide better speed
	.if VFW_ENABLED = 1
		.echo "VFW code ENABLED"
+		JSR VFW_CODE

	.else
		.echo "VFW code DISABLED"
			
+		LDA $D50000,x 		; get top rows of character
		STA [$06],y		; copy to RAM
              
		LDA $12                  
		CMP #$03                ; Skip the bottom 4 rows since theses overlap the next character in ROM
		BCC +

		LDA $D50008,X           ; get bottom rows of character
		STA [$0C],Y           

	.endif
		

+		PLY                      
		REP #$20                 
		INX                      ; move to next char row
		INY                      ; 
		INY                      ; skip a memory location as every other byte is the second bitplane
		DEC $12                  
		BNE NextRow       

	.if VFW_ENABLED = 1
		; buggy, causes crashes
		JSR TEST_COL
	.endif

		PLP                      
		RTS                      

		.Eop (0)

		.Patch ($44B0)
		.MEM 8
		LDA #$0E		; multiplier = $0E = 14 (new byte size of a character)
		.Eop (0)

		.Patch ($44CB)	
		.MEM 8
		LDA #$0E		; multiplier = $0E = 14 (new byte size of a character)
		.Eop (0)

		.Patch ($44F6)	
		.MEM 16
		CMP #$0010		; Change the number of columns to fill up when during a [BREAK] from 8 to 16
		.Eop (0)

		.Patch ($44FB)	
		.MEM 16
		LDA #$003E		; The character to use when filling up the columns
		.Eop (0)

		.incsrc "dict.asm"
		.incsrc "autowrap.asm"
	.if VFW_ENABLED = 1
		.incsrc "vfw.asm"
	.endif

		.Patch ($158000)	
	.if VFW_ENABLED = 1
		.incbin "rsrc\fontvfw.bin"
	.else
		.incbin "rsrc\font8x14.bin"
	.endif
		.Eop (0)

		.Patch ($B397)
		.INDEX 8
		.MEM 16
		LDA #!WELCOME_MSG_PTR              
		LDX #^WELCOME_MSG_PTR + $C0                
		.Eop (0)

		.Patch ($B529)
		.MEM 16
		LDA #!START_MSG_PTR
		STA $090A 
		LDA #^START_MSG_PTR + $C0
		.Eop (0)
		
		.Patch (WELCOME_MSG_PTR)
		.asc	"Which one do you wanna play?", 0 

START_MSG_PTR	.asc	$20, "Press ",$14, "START",$13," to play",$C5,0
SAVE_MSG	.asc 	"Wanna Save? Save Don't Save",0

		.Eop (0)

;AA6E Chapter pointers!

		.IPSClose (0)	; Close IPS Output File.
