; SMC header constants – ca65 port
; (direct translation from x816; EQU → assignment)

SMC_HDR_SZ          = $200
SMC_ID1             = $AA
SMC_ID2             = $BB

; --- File Type ---
SMC_FTYPE_GFILE_SNS = 4
SMC_FTYPE_SFILE_SNS = 5
SMC_FTYPE_GFILE_PCE = 2
SMC_FTYPE_SFILE_PCE = 3
SMC_FTYPE_GFILE_SMD = 6
SMC_FTYPE_SFILE_SMD = 7

; --- Game Mode ---
SMC_EMU_GMODE_0     = (1 << 7)
SMC_EMU_GMODE_2     = (1 << 1)
SMC_EMU_GMODE_3     = 0

; --- Multi-File Indicator ---
SMC_EMU_MULTI_Y     = (1 << 6)
SMC_EMU_MULTI_N     = 0

; --- Save RAM Mapping ---
SMC_EMU_SMODE1      = 0
SMC_EMU_SMODE2      = (1 << 5)

; --- DRAM (Game Emulation) Mapping ---
SMC_EMU_DMODE20     = 0
SMC_EMU_DMODE21     = (1 << 4)

; --- Save RAM Size ---
SMC_EMU_SRAMOFF     = 0
SMC_EMU_SRAM16K     = (1 << 2)
SMC_EMU_SRAM64K     = (2 << 2)
SMC_EMU_SRAM256K    = (3 << 2)

; --- DSP Area Mapping ---
SMC_EMU_EXT_ON      = 1
SMC_EMU_EXT_OFF     = 0
