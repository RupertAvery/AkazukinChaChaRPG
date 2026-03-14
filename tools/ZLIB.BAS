Attribute VB_Name = "modmain"
'  Declares and Wrappers for PB-DLL and PB-CC 32-bit
'  using zlib32.dll compression library. This is not a
'  full translation of the zlib api, but it is enough
'  to perform some basic compression/decompression of
'  strings and files.
'
'  By Don Dickinson
'  ddickinson@usinternet.com
'  dickinson.basicguru.com
'
'  Hereby Public Domain. Provided in good faith by the auther
'  Don Dickinson. Your use or mis-use of this code impies that
'  you hold the author harmless of all effects and side-effects
'  of its use.
'


Global g_gzLastError As String
Const DECOMPRESS_BLOCK_SIZE = 100000

Const Z_OPEN_READ$ = "rb"
Const Z_OPEN_WRITE$ = "wb"

Const Z_NO_FLUSH% = 0
Const Z_PARTIAL_FLUSH% = 1
Const Z_SYNC_FLUSH% = 2
Const Z_FULL_FLUSH% = 3
Const Z_FINISH% = 4

Const Z_OK% = 0
Const Z_STREAM_END% = 1
Const Z_NEED_DICT% = 2
Const Z_ERRNO% = -1
Const Z_STREAM_ERROR% = -2
Const Z_DATA_ERROR% = -3
Const Z_MEM_ERROR% = -4
Const Z_BUF_ERROR% = -5
Const Z_VERSION_ERROR% = -6

Const Z_NO_COMPRESSION% = 0
Const Z_BEST_SPEED% = 1
Const Z_BEST_COMPRESSION% = 9
Const Z_DEFAULT_COMPRESSION% = -1

Const Z_FILTERED% = 1
Const Z_HUFFMAN_ONLY% = 2
Const Z_DEFAULT_STRATEGY% = 0

Const Z_BINARY% = 0
Const Z_ASCII% = 1
Const Z_UNKNOWN% = 2

Const Z_DEFLATED% = 8

Declare Function compress Lib "zlib.dll" _
        (compr As Any, comprLen As Long, buf As Any, _
            ByVal buflen As Long) As Long

Declare Function uncompress Lib "zlib.dll" _
        (uncompr As Any, uncomprLen As Long, compr As Any, _
            ByVal lcompr As Long) As Long

Declare Function gzopen Lib "zlib.dll" _
        (zFile As String, zMode As String) As Long

Declare Function gzread Lib "zlib.dll" _
        (ByVal file As Long, uncompr As Any, _
            ByVal uncomprLen As Long) As Long

Declare Function gzwrite Lib "zlib.dll" _
        (ByVal file As Long, uncompr As Any, _
            ByVal uncomprLen As Long) As Long

Declare Function gzclose Lib "zlib.dll" _
        (ByVal file As Long) As Long

'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
'  gzGetLastError
'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
Function gzGetLastError() As String
   gzGetLastError = g_gzLastError
End Function

'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
'  gzCompressFile
'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
Function gzCompressFile(inFile As String, outFile As String) As Long

   Dim hInput As Long
   Dim hOutput As Long
   Dim iReturn As Long
   Dim i As Long
   Dim iBlocks As Long
   Dim iLeft As Long
   Dim sInput As String

   '- Initialize the error message
   g_gzLastError = "Success"

   '- The input must exist
   If Dir$(inFile) = "" Then
      g_gzLastError = "Input file " + inFile + " not found"
      GoTo gzCompresssFile_Error
   End If

   '- The output cannot exist
   If Dir$(outFile) <> "" Then
      g_gzLastError = "Output file: " + outFile + " already exists"
      GoTo gzCompresssFile_Error
   End If
 
   '- Tell zLib to open the output file
   hOutput = gzopen(ByVal outFile, Z_OPEN_WRITE$)
   If hOutput = 0 Then
      g_gzLastError = "zLib is unable to open output file: " + outFile
      GoTo gzCompresssFile_Error
   End If

   '- Use PB to open the input file
   On Error Resume Next
   hInput = FreeFile
   Open inFile For Binary Shared As #hInput
   If Err Then
      hInput = 0
      g_gzLastError = "Unable to open input file: " + inFile + " Error =" + Str$(Err)
      GoTo gzCompresssFile_Error
   ElseIf LOF(hInput) < 1 Then
      g_gzLastError = "Input file: " + inFile + " is zero-length"
      GoTo gzCompresssFile_Error
   End If

   '- Get memory for the input buffer
   On Error Resume Next
   sInput = String$(LOF(hInput), 0)
   If Err Then
      g_gzLastError = "Error allocating " + Format$(LOF(hInput)) + " bytes of memory"
      GoTo gzCompresssFile_Error
   End If

   '- Fill the decompression (input) buffer with the contents
   '  of the input file.
   '
   Get #hInput, , sInput
   If Err Then
      g_gzLastError = "Error reading from: " + inFile + " Error =" + Str$(Err)
      GoTo gzCompresssFile_Error
   End If

   '- Compress the data to the output file
   iReturn = gzwrite(hOutput, ByVal StrPtr(sInput), Len(sInput))
   If iReturn <> Len(sInput) Then
      g_gzLastError = "Error compressing data buffer: " + Format$(iReturn)
      GoTo gzCompresssFile_Error
   End If

   iLeft = LOF(hInput) Mod DECOMPRESS_BLOCK_SIZE
   iBlocks = (LOF(hInput) - iLeft) / DECOMPRESS_BLOCK_SIZE
   sInput = Space$(DECOMPRESS_BLOCK_SIZE)
   If Err Then
      g_gzLastError = "Error allocating " + Format$(DECOMPRESS_BLOCK_SIZE) + " bytes of memory"
      GoTo gzCompresssFile_Error
   End If

   For i = 1 To iBlocks
      Get #hInput, , sInput
      If Err Then
         g_gzLastError = "Error reading from: " + inFile + " Error =" + Str$(Err)
         GoTo gzCompresssFile_Error
      End If

      iReturn = gzwrite(hOutput, ByVal StrPtr(sInput), Len(sInput))
      If iReturn <> Len(sInput) Then
         g_gzLastError = "Error compressing data buffer: " + Format$(iReturn)
         GoTo gzCompresssFile_Error
      End If
   Next i

   If iLeft > 0 Then
      sInput = Space$(iLeft)
      If Err Then
         g_gzLastError = "Error allocating " + Format$(iLeft) + " bytes of memory"
         GoTo gzCompresssFile_Error
      End If

      Get #hInput, , sInput
      If Err Then
         g_gzLastError = "Error reading from: " + inFile + " Error =" + Str$(Err)
         GoTo gzCompresssFile_Error
      End If

      iReturn = gzwrite(hOutput, ByVal StrPtr(sInput), Len(sInput))
      If iReturn <> Len(sInput) Then
         g_gzLastError = "Error compressing data buffer: " + Format$(iReturn)
         GoTo gzCompresssFile_Error
      End If
   End If

   '- Clean up and return OK
   '  If we make it this far, then the
   '  compression worked!
   '
   Close #hInput
   gzclose hOutput
   gzCompressFile = -1
   '============
   Exit Function
   '============

gzCompresssFile_Error:
   If hInput Then Close hInput
   If hOutput Then gzclose hOutput
   gzCompressFile = 0

End Function

'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
'  gzUncompressFile
'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
Function gzUncompressFile(compFile As String, outFile As String) As Long

   Dim hInput As Long
   Dim hOutput As Long
   Dim iReturn As Long
   Dim iCount As Long
   Dim sOutput As String

   '- Initialize the error message
   g_gzLastError = "Success"

   '- The input must exist
   If Dir$(compFile) = "" Then
      g_gzLastError = "Compressed file " + compFile + " not found"
      GoTo gzDecompresssFile_Error
   End If

   '- The output cannot exist
   If Dir$(outFile) <> "" Then
      g_gzLastError = "Output file: " + outFile + " already exists"
      GoTo gzDecompresssFile_Error
   End If

   '- Tell zLib to open the output file
   hInput = gzopen(ByVal compFile, Z_OPEN_READ)
   If hInput = 0 Then
      g_gzLastError = "zLib is unable to open compressed file: " + compFile
      GoTo gzDecompresssFile_Error
   End If

   '- Use PB to open the output file
   On Error Resume Next
   hOutput = FreeFile
   Open outFile For Binary As #hOutput
   If Err Then
      hOutput = 0
      g_gzLastError = "Unable to open output file: " + compFile + " Error =" + Str$(Err)
      GoTo gzDecompresssFile_Error
   End If

   sOutput = String(DECOMPRESS_BLOCK_SIZE, 0)
   Do
      iCount = iCount + 1

      iReturn = gzread(hInput, ByVal StrPtr(sOutput), DECOMPRESS_BLOCK_SIZE)
      If iReturn < 1 Then
         Exit Do
      ElseIf iReturn < DECOMPRESS_BLOCK_SIZE Then
         sOutput = Left$(sOutput, iReturn)
         Put #hOutput, , sOutput
         Exit Do
      Else
         Put #hOutput, , sOutput
      End If
      If Err Then
         g_gzLastError = "Error writing output file: " + outFile + " Error =" + Str$(Err)
         GoTo gzDecompresssFile_Error
      End If

   Loop

   '- Clean up and return OK
   '  If we make it this far, then the
   '  compression worked!
   '
   Close #hOutput
   gzclose hInput
   gzUncompressFile = -1
   '============
   Exit Function
   '============

gzDecompresssFile_Error:
   If hOutput Then Close hOutput
   If hInput Then gzclose hInput
   gzUncompressFile = 0

End Function

'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
'  gzCompressString
'  Compresses the string
'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
Function gzCompressString(ByVal deString As String, compString As String) As Long

   Dim iReturn As Long
   Dim iComp As Long
   Dim iDeComp As Long

   If Len(deString) < 1 Then
      gzCompressString = 0
   Else

      '- Calculate and allocate the compression buffer.
      compString = String$(Len(deString) * 1.2 + 12, 0)
      iComp = Len(compString)
      iDeComp = Len(deString)

      '- Compress it
      iReturn = compress(ByVal StrPtr(compString), iComp, ByVal StrPtr(deString), iDeComp)
      If iReturn = Z_OK Then

         '- compString will contain the length of the decompressed buffer
         '  in the first 4 bytes.
         '
         compString = Str(iDeComp) + Left(compString, iComp)
         gzCompressString = -1
      Else
         compString = ""
         g_gzLastError = "Error compressing buffer. zLib err =" + Str$(iReturn)
         gzCompressString = 0
      End If
   End If

End Function

'~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~
Function gzDecompressString(ByVal compString As String, deString As String) As Long

   Dim iReturn As Long
   Dim iComp As Long
   Dim iDeComp As Long

   iComp = Len(compString)
   If iComp < 5 Then
      gzDecompressString = 0
   Else

      '- The first 4 bytes contain the length of the decompressee string
      iDeComp = CvL(Left$(compString, 4))
      iComp = iComp - 4
      compString = Mid$(compString, 5)

      '- Create the decompression buffer
      deString = Space$(iDeComp)
      iReturn = uncompress(ByVal StrPtr(deString), iDeComp, ByVal StrPtr(compString), iComp)
      If iReturn = Z_OK Then
         gzDecompressString = -1
      Else
         gzDecompressString = 0
      End If
   End If

End Function

                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      