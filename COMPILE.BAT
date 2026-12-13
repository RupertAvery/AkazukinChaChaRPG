@ECHO ON

SET BINPATH=bin
SET SRCPATH=src
SET ROMPATH=rom

SET TARGET=trans
SET ACC_ROM=aka.smc
SET SNES_LINK=ca65.exe
SET LINK_OPTS=-l %ACC_LST% --cpu 65816
SET SNES_PATCH=ips.exe
SET SNES_EXEC=Snes9X1.43.ep9r8.exe

SET ACC_OUT=%SRCPATH%\%TARGET%.bin
SET ACC_LST=%SRCPATH%\%TARGET%.lst
SET ACC_DEST=%ROMPATH%\%ACC_ROM%

SET PATH=%PATH%;C:\Tools\compilers\cc65\bin

REM "%SNES_LINK%" %LINK_OPTS% %SRCPATH%\%TARGET%.asm 

ca65 --cpu 65816 -I src -o obj/trans.o src/trans.asm
ld65 -C trans.cfg -o patch.ips obj/trans.o 

REM "%BINPATH%\%SNES_PATCH%" %ACC_DEST% %ACC_OUT% 

REM "%BINPATH%\%SNES_EXEC%" %ACC_DEST%
