;====================================================================
; IPS LoROM Macros by FH <fh512@yahoo.co.uk>
; Big thanks to DF for fixing the Module setup with the x816 version.
; Ver 4.0  22/05/4
;====================================================================
.org $008000
IPS_SMCHDR_YES	EQU	1
IPS_SMCHDR_NO	EQU	0
IPS_OBJ_YES	EQU	1
IPS_OBJ_NO	EQU	0
PATCH .MACRO (ADDR)
  .MODULE _+ADDR                  ; append '_' to address for module name 
  @STEP1 = ADDR && $3FFFFF        ; convert rom address to absolute...
  @TESTBANK = ^ADDR && $01	;note possible 32k adjust.

;do low2hi.
  @STEP2 = ((@STEP1 /2) && $FF0000) || !ADDR 	;semi bank convert
  .IF @TESTBANK = 0				;check for adjust.
     @STEP3 = @STEP2 && $FF7FFF	;REMOVE LOWRAM BANK OFFSET.
  .ELSE
     @STEP3 = @STEP2			;data is OK.
  .ENDIF

  .IF IPS_SMCHDR = IPS_SMCHDR_YES
     @ND = @STEP3 + $000200  	; account for smc header
  .ELSE
     @ND = @STEP3			;no header.
  .ENDIF

  .DCB ^@ND                       ; write destination file offset
  .DCB >@ND
  .DCB <@ND

;DATA LENGTH SECTION.
  @DATA_LENGTH = @END - @BEGIN    ; write patch length
  .DCB >@DATA_LENGTH
  .DCB <@DATA_LENGTH
  .BASE ADDR                      ; set address to assemble code at
  @BEGIN                          ; start of code
.ENDM

EOP  .MACRO (NULL)
  @END                            ; end of code
  .END                            ; end base directive
  .END                            ; end module directive
.ENDM

ENDH2L  .MACRO (NULL)
  .END                            ; end module directive
.ENDM

RLE	.MACRO (ADDR,NO_OF_BYTES,VALUE)
.DCB ^ADDR
.DCB >ADDR
.DCB <ADDR
.DCW $0000
.DCB >NO_OF_BYTES
.DCB <NO_OF_BYTES
.DCB VALUE
.ENDM


H2L	.MACRO (H_ADDR)
; (I MAY ADD A FAST DETECT LATER ON). USE @L_ADDR AS ADDRESS.
  .MODULE _+ADDR                  ; append '_' to address for module name 
  @TEMP1 = ^H_ADDR <<17
  .IF !H_ADDR > $7FFF
     @TEMP2 = (H_ADDR && $00FFFF) + $010000
  .ELSE
     @TEMP2 = (H_ADDR && $00FFFF) + $008000
  .ENDIF
     @L_ADDR = @TEMP1 + @TEMP2
.ENDM

PATCH_SMCHDR .MACRO (ADDR)
  .MODULE _+ADDR                  ; append '_' to address for module name 
  @ND = ADDR && $1ff        	; convert rom address 512-byte header range.
;place converted address.
  .DCB ^@ND                       ; write destination file offset
  .DCB >@ND
  .DCB <@ND
;DATA LENGTH SECTION.
  @DATA_LENGTH = @END - @BEGIN    ; write patch length
  .DCB >@DATA_LENGTH
  .DCB <@DATA_LENGTH
  .BASE ADDR                      ; set address to assemble code at
  @BEGIN                          ; start of code
.ENDM


IPSOPEN	.MACRO (NULL)
  .IF IPS_OBJ = IPS_OBJ_NO
     .DB "PATCH"
  .ENDIF
.ENDM


IPSCLOSE .MACRO (NULL)
  .IF IPS_OBJ = IPS_OBJ_NO
     .DB "EOF"
  .ENDIF
.ENDM



;-------------------------------------------------------------------
; Colour Word Macro.
COLWRD  .MACRO (BLUE,GREEN,RED)
        .DCW ((BLUE*1024)+(GREEN<<5))+RED
        .ENDM
;-------------------------------------------------------------------
; Colour Word Macro.
TLPCOL  .MACRO (RED,GREEN,BLUE)
	.COLWRD (BLUE/8,GREEN/8,RED/8)
        .ENDM