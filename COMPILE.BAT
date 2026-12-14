@ECHO OFF
REM ==========================================================================
REM Build the Akazukin Chacha translation.
REM
REM   COMPILE.BAT                      code patch only:  patch.ips, code.sfc
REM   COMPILE.BAT translation.json     also inserts the translation: patched.sfc
REM
REM Needs cc65 (ca65 + ld65, README section 10) and Python 3.  Set CC65_HOME
REM if cc65 is not on PATH or in C:\Tools\compilers\cc65.
REM ==========================================================================
SETLOCAL
CD /D "%~dp0"

IF "%CC65_HOME%"=="" SET "CC65_HOME=C:\Tools\compilers\cc65"
SET "PATH=%CC65_HOME%\bin;%PATH%"
SET "CLEAN=Akazukin Chacha (Japan).sfc"

IF NOT EXIST obj MKDIR obj

ECHO Assembling src\TRANS.ASM ...
ca65 --cpu 65816 -I src -l obj\trans.lst -o obj\trans.o src\TRANS.ASM || GOTO :fail
ld65 -C trans.cfg -m obj\trans.map -o patch.ips obj\trans.o || GOTO :fail

ECHO Applying patch.ips to "%CLEAN%" ...
python tools\insert_translation.py --ips patch.ips -o code.sfc || GOTO :fail

IF "%~1"=="" GOTO :done
ECHO Inserting %1 ...
python tools\insert_translation.py "%~1" --ips patch.ips -o patched.sfc || GOTO :fail

:done
ECHO Build OK.
EXIT /B 0

:fail
ECHO Build FAILED.
EXIT /B 1
