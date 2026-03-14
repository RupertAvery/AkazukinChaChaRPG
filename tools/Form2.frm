VERSION 5.00
Begin VB.Form Form1 
   Caption         =   "Form1"
   ClientHeight    =   4155
   ClientLeft      =   60
   ClientTop       =   450
   ClientWidth     =   6465
   LinkTopic       =   "Form1"
   ScaleHeight     =   4155
   ScaleWidth      =   6465
   StartUpPosition =   3  'Windows Default
   Begin VB.TextBox Text1 
      BeginProperty Font 
         Name            =   "Fixedsys"
         Size            =   9
         Charset         =   0
         Weight          =   400
         Underline       =   0   'False
         Italic          =   0   'False
         Strikethrough   =   0   'False
      EndProperty
      Height          =   4095
      Left            =   0
      Locked          =   -1  'True
      MultiLine       =   -1  'True
      ScrollBars      =   2  'Vertical
      TabIndex        =   0
      Top             =   0
      Width           =   6375
   End
End
Attribute VB_Name = "Form1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Dim Pattern As String
Dim hFile As Long
Dim saveloc As Long
Dim enableCompression As Boolean

Private Type REFERENCE
    Address As Long
    Name As String
End Type

Private Type DEFINITION
    Address As Long
    Name As String
End Type

'BLURB 1    16 x 3
'BLURB 2    10 x 3
'BLURB 3    8 x 2
'BLURB 4    8 x 2 EX
'BLURB 5    8 x 1 EX
'BLURB 6    16 x 3 EX
'BLURB 7    16 x 4
'BLURB 8    16 x 3

Dim DEFs(1000) As DEFINITION
Dim REFs(1000) As REFERENCE
Dim RefCount As Long
Dim DefCount As Long

Private Sub Form_Load()

    hFile = FreeFile
    
    hFile = FreeFile
    Open App.Path & "\aka.smc" For Binary As hFile
    'Open App.Path & "\Akazukin Cha Cha (j) Hacked.smc" For Binary As hFile
    
    Pattern = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789  .,;:! ? ""'~@#%^&*-=_+ ()<>[]{}"
    
    'ProcessFile App.Path & "\COMPRESSED.txt"
    ProcessFile App.Path & "\trans4.txt"
    'ProcessFile App.Path & "\trans4tagalog.txt"
    
    Close hFile
End Sub

Private Sub ProcessFile(filename As String)
Dim srcfile As Long
Dim pointer As Long
Dim offset As Long
Dim script As String
Dim bb As Long

    srcfile = FreeFile
    
    Open filename For Input As srcfile
    
    Line Input #srcfile, stemp
    offset = CLng(stemp)
    
    Line Input #srcfile, stemp
    enableCompression = Trim(stemp) = "Yes"
    
    While Not EOF(srcfile)
        Line Input #srcfile, stemp
        If Len(stemp) > 0 Then
            If Left(stemp, 2) <> "//" Then
                pointer = CLng(Mid(stemp, 1, 7))
                script = Mid(stemp, 9)
                WriteROM pointer, offset, Parse(offset, script)
            End If
        End If
    Wend
    
    Text1.text = Text1.text & "Labels:" & vbCrLf
    For i = 0 To DefCount - 1
        b = False
        For j = 0 To RefCount - 1
            If DEFs(i).Name = REFs(j).Name Then
                b = True
                Exit For
            End If
        Next
        If Not b Then
            bb = bb + 1
            bbb = "U"
        Else
            bbb = ""
        End If
        
        Text1.text = Text1.text & Hex(DEFs(i).Address) & ": " & DEFs(i).Name & " " & bbb & vbCrLf
    Next

    Text1.text = Text1.text & vbCrLf
    Text1.text = Text1.text & DefCount & " labels, " & bb & " unreferenced" & vbCrLf
    Text1.text = Text1.text & vbCrLf
    
    bb = 0
    Dim tempaddress(2) As Byte
    Text1.text = Text1.text & "References:" & vbCrLf
    For i = 0 To RefCount - 1
        b = False
        For j = 0 To DefCount - 1
            If REFs(i).Name = DEFs(j).Name Then
                tempaddress(0) = (DEFs(j).Address And &HFF)
                tempaddress(1) = (DEFs(j).Address \ &H100) And &HFF
                tempaddress(2) = &HC0 + (DEFs(j).Address \ &H10000) And &HFF
                WriteROMDirect REFs(i).Address, tempaddress
                b = True
                Exit For
            End If
        Next
        If Not b Then
            bb = bb + 1
            bbb = "U"
        Else
            bbb = ""
        End If
        
        Text1.text = Text1.text & Hex(REFs(i).Address) & ": " & REFs(i).Name & " " & bbb & vbCrLf
    Next

    Text1.text = Text1.text & vbCrLf
    Text1.text = Text1.text & RefCount & " references, " & bb & " undefined" & vbCrLf
    Text1.text = Text1.text & vbCrLf

    Close srcfile

End Sub


Private Sub WriteROM(pointer As Long, offset As Long, data() As Byte)
Dim temp As Long
    temp = offset + &HC00000
    
    Put #hFile, pointer + 1, CByte(temp And &HFF)
    Put #hFile, pointer + 2, CByte((temp \ 256&) And &HFF)
    Put #hFile, pointer + 3, CByte((temp \ 65536) And &HFF)
    
    Put #hFile, offset + 1, data
    offset = offset + UBound(data) + 1
End Sub

Private Sub WriteROMDirect(ByVal offset As Long, data() As Byte)
    Put #hFile, offset + 1, data
End Sub

Private Function PrintByte(data() As Byte) As String
    For i = 0 To UBound(data)
        PrintByte = PrintByte & " " & Hex(data(i))
    Next
End Function

Private Function AddReference(Location As Long, Name As String)
    REFs(RefCount).Address = Location
    REFs(RefCount).Name = Name
    RefCount = RefCount + 1
End Function

Private Function AddDefinition(Location As Long, Name As String)
    DEFs(DefCount).Address = Location
    DEFs(DefCount).Name = Name
    DefCount = DefCount + 1
End Function

Private Function Parse(ByVal offset As Long, command As String) As Byte()
Dim output() As Byte
Dim temp() As Byte
Dim ptr As Long
Dim newLabel As String
Dim m() As String
Dim tempoff As Long

    ReDim output(5000)
    ptr = 0
    
    If enableCompression Then
        command = Replace(command, "Chacha", "[31]", , , vbBinaryCompare)
        command = Replace(command, "Shiine", "[32]", , , vbBinaryCompare)
        command = Replace(command, "Riiya", "[33]", , , vbBinaryCompare)
        command = Replace(command, "Seravi", "[34]", , , vbBinaryCompare)
        command = Replace(command, "Great Mother", "[36]", , , vbBinaryCompare)
        command = Replace(command, "Poponta", "[37]", , , vbBinaryCompare)
        command = Replace(command, "Nipopo", "[38]", , , vbBinaryCompare)
        command = Replace(command, "Holly", "[39]", , , vbBinaryCompare)
        command = Replace(command, "Lolly", "[3A]", , , vbBinaryCompare)
        
        command = Replace(command, "...", "[d5]", , , vbBinaryCompare)
    End If
    
    
    tempoff = offset + &HC00000
    
    For i = 1 To Len(command)
        Select Case Mid(command, i, 1)
        Case "["
            j = InStr(i, command, "]")
            k = Mid(command, i + 1, j - i - 1)
            Select Case k
            Case "TAB"
                output(ptr) = &H35
                ptr = ptr + 1
            
            Case "NORMAL", "/B", "/I"
                output(ptr) = &H13
                ptr = ptr + 1
            
            Case "BOLD", "B"
                output(ptr) = &H14
                ptr = ptr + 1
            
            Case "SMALL", "ITALIC", "I"
                output(ptr) = &H15
                ptr = ptr + 1
            
            Case "BLURB1"
                output(ptr) = &H20
                ptr = ptr + 1
                
            Case "BLURB2"
                output(ptr) = &H21
                ptr = ptr + 1
                
            Case "BLURB3"
                output(ptr) = &H22
                ptr = ptr + 1
                
            Case "BLURB4"
                output(ptr) = &H23
                ptr = ptr + 1
                
            Case "BLURB5"
                output(ptr) = &H24
                ptr = ptr + 1
                
            Case "BLURB6"
                output(ptr) = &H25
                ptr = ptr + 1
                
            Case "BLURB7"
                output(ptr) = &H26
                ptr = ptr + 1
                
            Case "BLURB8"
                output(ptr) = &H27
                ptr = ptr + 1
                
            Case "JUMP"
                output(ptr) = &H3
                ptr = ptr + 1
            
            Case "CHACHA"
                Writelong output, ptr, &H128
                ptr = ptr + 3
                
            Case "SHIINE"
                Writelong output, ptr, &H228
                ptr = ptr + 3
            
            Case "RIIYA"
                Writelong output, ptr, &H328
                ptr = ptr + 3
            
            Case "SERAVI"
                Writelong output, ptr, &HA28
                ptr = ptr + 3
            
            Case "BREAK"
                output(ptr) = &H1
                ptr = ptr + 1
            
            Case "END"
                output(ptr) = &H0
                ptr = ptr + 1
            
            Case "CHOICE2", "CHOOSE2"
                output(ptr) = &H18
                ptr = ptr + 1
            
            Case "CHOICE3", "CHOOSE3"
                output(ptr) = &H19
                ptr = ptr + 1
            
            Case "CHOICE4", "CHOOSE4"
                output(ptr) = &H1A
                ptr = ptr + 1
            
            Case "CHOICE5", "CHOOSE5"
                output(ptr) = &H1B
                ptr = ptr + 1
            
            Case "PAUSE"
                output(ptr) = &H9
                ptr = ptr + 1
            
            Case "PAW", "PAWS"
                output(ptr) = &HFC
                ptr = ptr + 1
            
            Case "TEARDROP"
                output(ptr) = &HFD
                ptr = ptr + 1
            
            Case "NOTE"
                output(ptr) = &HFE
                ptr = ptr + 1
            
            Case "HEART"
                output(ptr) = &HFF
                ptr = ptr + 1
           
            Case "RLABEL"
                j = InStr(i + 8, command, "[")
                If j = 0 Then j = Len(command) + 1
                newLabel = Mid(command, i + 8, j - i - 8)
                AddReference offset + ptr, newLabel
                i = j - 8
                
                ptr = ptr + 3
            
            Case "DLABEL"
                j = InStr(i + 8, command, "[")
                newLabel = Mid(command, i + 8, j - i - 8)
                AddDefinition offset + ptr, newLabel
                i = j - 8
            
            Case "TEST FLAG A"
                output(ptr) = &H4
                j = InStr(i + 13, command, "[")
                newLabel = Mid(command, i + 13, j - i - 13)
                b = CInt(Split(newLabel, ",")(0))
                c = CByte(Split(newLabel, ",")(1))
                output(ptr + 1) = ((b * 8) And &HFF) Or c
                output(ptr + 2) = b \ 32
                
                ptr = ptr + 3
                i = i + Len(newLabel)
                
            Case "SET FLAG A"
                output(ptr) = &H5
                j = InStr(i + 13, command, "[")
                newLabel = Mid(command, i + 12, j - i - 12)
                b = CInt(Split(newLabel, ",")(0))
                c = CByte(Split(newLabel, ",")(1))
                output(ptr + 1) = ((b * 8) And &HFF) Or c
                output(ptr + 2) = b \ 32
                
                ptr = ptr + 3
                i = i + Len(newLabel)
            
            Case "CLEAR FLAG A"
                output(ptr) = &H6
                j = InStr(i + 13, command, "[")
                newLabel = Mid(command, i + 14, j - i - 14)
                b = CInt(Split(newLabel, ",")(0))
                c = CByte(Split(newLabel, ",")(1))
                output(ptr + 1) = ((b * 8) And &HFF) Or c
                output(ptr + 2) = b \ 32
                
                ptr = ptr + 3
                i = i + Len(newLabel)
            
            Case Else
                output(ptr) = CByte("&H" & k)
                ptr = ptr + 1
            
            End Select

            i = i + Len(k) + 1
            
        Case Else
            
            output(ptr) = InStr(1, Pattern, Mid(command, i, 1)) - 1 + &H80
            ptr = ptr + 1
            
        End Select
    Next
    
    ReDim Preserve output(ptr - 1)
    
    Parse = output
End Function

Public Sub Writelong(data() As Byte, loc As Long, value As Long)
    data(loc + 0) = value And &HFF
    data(loc + 1) = (value \ 256&) And &HFF
    data(loc + 2) = (value \ 65536) And &HFF
End Sub

Public Sub Convert(text As String)
    
End Sub
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                      