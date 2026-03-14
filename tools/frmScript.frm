VERSION 5.00
Begin VB.Form frmDeScript 
   BorderStyle     =   1  'Fixed Single
   Caption         =   "DeScripter"
   ClientHeight    =   2895
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   5790
   LinkTopic       =   "Form1"
   MaxButton       =   0   'False
   MinButton       =   0   'False
   ScaleHeight     =   2895
   ScaleWidth      =   5790
   StartUpPosition =   3  'Windows Default
   Begin VB.TextBox Text1 
      Height          =   2895
      Left            =   0
      MultiLine       =   -1  'True
      ScrollBars      =   3  'Both
      TabIndex        =   0
      Top             =   0
      Width           =   5775
   End
End
Attribute VB_Name = "frmDeScript"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Dim ROM() As Byte
Dim ROMs As String

Dim jisstart As String
Dim jisend As String
Dim donetext As String
Dim labelstack(20000) As Long
Dim stackptr As Long
Dim showadd As Boolean
Dim script As String
Dim scriptptr As Long
Dim maxscriptlen As Long

Dim ConversionTable As New Collection

Private Type ALIAS_HOLDER
    NewName As String
    Address As String
End Type

Dim Aliases(20000) As ALIAS_HOLDER
Dim AliasCtr As Long
Dim newline As Boolean


Public Function FindAlias(Address As String) As String
    FindAlias = ""
    For i = 0 To AliasCtr
        If Aliases(i).Address = Address Then
            FindAlias = Aliases(i).NewName
            Exit Function
        End If
    Next
End Function

Public Function AddNewAlias(Address As String) As String
    temp = FindAlias(Address)
    If temp = "" Then
        Aliases(AliasCtr).Address = Address
        Aliases(AliasCtr).NewName = "$" & Address
        AddNewAlias = Aliases(AliasCtr).NewName
        AliasCtr = AliasCtr + 1
    Else
        AddNewAlias = temp
    End If
End Function

Public Function Reversebytes(bytestr As String) As String
    Reversebytes = Right(bytestr, 2) & Mid(bytestr, 3, 2) & Left(bytestr, 2)
End Function

Public Function Reversebytes2(bytestr As String) As String
    Reversebytes2 = ChrB("&h" & Right(bytestr, 2)) & ChrB("&h" & Mid(bytestr, 3, 2)) & ChrB("&h" & Left(bytestr, 2))
End Function

Public Function FindPointer(Address As Long) As String
Dim temp As Long

    bfound = False
    cmpr = Reversebytes(Hex(ConvertAddress(Address, 1)))
    
    temp = Address And &HFFFF
    
    j = InStrB(1, ROMs, Reversebytes2(Hex(ConvertAddress(Address, 1))))
    While j <= &H70000 And j <> 0
        If j >= &H4D39 And j <= &H32000 Then
        FindPointer = FindPointer & "&h" & Hex(j - 1) & vbCrLf
        End If
        j = InStrB(j + 1, ROMs, Reversebytes2(Hex(ConvertAddress(Address, 1))))
    Wend
    
    If Len(FindPointer) > 0 Then
        FindPointer = Left(FindPointer, Len(FindPointer) - 2)
        FindPointer = FindPointer & ","
    End If
End Function


Public Function ConvertAddress(Address As Variant, mode As Integer)
Dim tempaddress
Dim chunk As Long
Dim memloc As Long

    Select Case mode
    Case 0
        chunk = Int(Address / &H8000&)
        memloc = Address Mod &H8000&
        Select Case chunk
        Case 0 To 63
            tempaddress = (bank * &H1000) + memloc + &H8000&
        Case 64 To 124
            If chunk Mod 2 = 0 Then
                tempaddress = (64 + chunk / 2 * &H1000) + memloc
            Else
                tempaddress = (64 + chunk / 2 * &H1000) + memloc + &H8000&
            End If
        Case Else
            tempaddress = Address
        End Select
    Case 1
        tempaddress = Address + &HC00000
    End Select

    ConvertAddress = tempaddress
End Function

Private Sub ReadTable()
Dim temp As String
Dim i As Long

    Open App.Path & "\..\tables\akazukin cha cha (J) (JIS).tbl" For Input As 1
    'Open App.Path & "\AKAZUKIN CHA CHA (J) (Unicode).tbl" For Input As 1
    While Not EOF(1)
        Dim myEntry As New Class1
        
        Line Input #1, temp
        splitter = InStr(1, temp, "=")
        
        myEntry.code = Mid(temp, 1, splitter - 1)
        myEntry.equiv = Mid(temp, splitter + 1, Len(temp) - splitter + 1)
        myEntry.isJIS = Left(myEntry.equiv, 3) = jisstart
        
        ConversionTable.Add myEntry, myEntry.code
        
        Set myEntry = Nothing
    Wend
    Close
    
    donetext = donetext & ConversionTable.Count & " entries in table file." & vbCrLf
    Text1.Text = donetext

End Sub

Private Sub Form_Load()
Dim i As Long
Dim jismode As Boolean
Dim scriptcode As String
Dim j As Long, k As Long, l As Long, m As String, n As Long, r As Long
    
    Me.Show
    
    jisstart = ""
    jisend = ""
    
    jisstart = Chr("&h1B") & Chr("&h24") & Chr("&h42")
    jisend = Chr("&h1B") & Chr("&h28") & Chr("&h4A")

    ReadTable
    
    Open App.Path & "\..\rom\Akazukin Cha Cha (J).smc" For Binary As 1
        ReDim ROM(LOF(1))
        Get #1, , ROM
    Close
    
    ROMs = ROM
    
    donetext = donetext & "Loaded ROM file." & vbCrLf
    Text1.Text = donetext
    
    scriptptr = 1
    maxscriptlen = 1000000
    script = Space(maxscriptlen)
    
    RipScript "Script1", &H3E27A, &H3FFC9, False
    RipScript "Script2", &H40000, &H4FFBE, False
    RipScript "Script3", &H50000, &H5FD04, False
    RipScript "Script4", &H60000, &H63FB5, False
    
    script = Replace(script, "[RLABEL]$C3E25E", "[5E][E2][C3]")
    
    Dim copyscript As String
    copyscript = script

    Text1.Text = donetext & "Processing " & scriptfile & "... Complete!" & vbCrLf
    donetext = Text1.Text

    Text1.Text = donetext & "Removing unused labels... "
    DoEvents

    j = InStr(1, script, "[DLABEL]")
    Do While j <> 0
        k = InStr(j + 1, script, "[")
        If k - j - 8 > 10 Then
            k = InStr(j + 1, script, vbCrLf)
        End If

        m = Mid$(script, j + 8, k - j - 8)
        
        n = 0
        l = InStr(1, script, "[RLABEL]" & m)
        Do While l <> 0
            n = n + 1
            r = l
            l = InStr(r + 1, script, "[RLABEL]" & m)
        Loop
        
        If n = 0 Then
            copyscript = Replace(copyscript, "[DLABEL]" & m, "")
            Text1.Text = donetext & "Removing unused labels... " & Int((j / Len(script)) * 100) & "%"
            DoEvents
        End If
        
        j = InStr(j + 1, script, "[DLABEL]")
    Loop

    Text1.Text = donetext & "Scanning for undefined labels... " & vbCrLf
    DoEvents

    script = copyscript
    
    
    j = InStr(1, script, "[RLABEL]")
    Do While j <> 0
        k = InStr(j + 1, script, "[")
        If k - j - 8 > 10 Then
            k = InStr(j + 1, script, vbCrLf)
        End If
        
        m = Mid$(script, j + 8, k - j - 8)
        m = Replace(m, vbCrLf, "")
        
        n = 0
        
        l = InStr(1, script, "[DLABEL]" & m & "[")
        Do While l <> 0
            n = n + 1
            l = InStr(l + 1, script, "[DLABEL]" & m & "[")
        Loop
        If n = 0 Then
            Debug.Print "Undefined label: " & m
            z = z + 1
        End If
        
        j = InStr(j + 1, script, "[RLABEL]")
    Loop
    
    Debug.Print "(" & z & ")"
    
    donetext = donetext & scriptfile & " completed." & vbCrLf
    
    script = Left(script, scriptptr)
    
    Open App.Path & "\accscript.txt" For Output As 1
        Print #1, script
    Close
    
    
    Set ConversionTable = Nothing
    
    Text1.Text = donetext & "Done!"
    
End Sub

Sub WriteAddress(i As Long)
Dim sAlias As String
    If showadd Then
        If newline Then ConcatString FindPointer(i - 1)
        sAlias = AddNewAlias(Hex(ConvertAddress(i - 1, 1)))
        ConcatString "[DLABEL]" & sAlias
        showadd = False
        newline = False
    End If
End Sub


Public Sub RipScript(scriptfile As String, startaddr As Long, endaddr As Long, showcodes As Boolean)
Dim bfound As Boolean
Dim i As Long
Dim a As String
Dim lTemp As Long
Dim lFlag As Long
Dim lBit As Long
Dim scriptcode As String
Dim j As Long, k As Long, l As Long, m As String, n As Long
    
    showadd = True
    
    ConcatString "; ---- " & scriptfile & " starts here ---- " & vbCrLf
    
    For i = startaddr To endaddr
        'For j = 0 To stackptr - 1
        '    If i = labelstack(j) Then
        '        ConcatString vbCrLf
        '        showadd = False
        '    End If
        'Next
        
        Select Case ROM(i)
        'Process script codes
        Case &HFF
            i = i + 1
            Select Case ROM(i)
            Case &H0
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
                
                ConcatString "[END]" & vbCrLf
                showadd = True
                newline = True
                
            Case &H9
                If jismode Then ConcatString jisend
                jismode = False
                ConcatString "[PAUSE]"
                showadd = True
                
            Case &H1
                If jismode Then ConcatString jisend
                jismode = False
                'ConcatString "[BREAK]"
            
            Case &H13
                If jismode Then ConcatString jisend
                jismode = False
                ConcatString "[NORMAL]"
                
            Case &H14
                If jismode Then ConcatString jisend
                jismode = False
                ConcatString "[BOLD]"
            
            Case &H15
                If jismode Then ConcatString jisend
                jismode = False
                ConcatString "[ITALIC]"
            
            Case &H20 To &H27
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
                
                ConcatString "[BLURB" & (ROM(i) - &H1F) & "]"
            
            Case &H28
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
                
                scriptcode = ""
                For r = i + 1 To i + 2
                    scriptcode = scriptcode & "[" & FormatEx(Hex(ROM(r)), "00") & "]"
                Next

                Select Case scriptcode
                Case "[5F][01]"
                    scriptcode = "[SAVEBIRD]"
                Case "[01][00]"
                    scriptcode = "[CHACHA]"
                Case "[02][00]"
                    scriptcode = "[SHIINE]"
                Case "[03][00]"
                    scriptcode = "[RIYA]"
                Case Else
                    scriptcode = "[28]" & scriptcode
                End Select

                ConcatString scriptcode
                
                i = i + 2
            
            Case &H18, &H19, &H1A, &H1B
                b = ROM(i)
                
                    If jismode Then ConcatString jisend
                    jismode = False
                    
                    scriptcode = ""
                    
                    j = ROM(i) - &H16
                    While j > 0
                        a = ""
                                                
                        For r = i + 3 To i + 1 Step -1
                            'scriptcode = scriptcode & FormatEx(Hex(ROM(r)), "00")
                            a = a & FormatEx(Hex(ROM(r)), "00")
                        Next
                        
                        scriptcode = scriptcode & "[RLABEL]" & AddNewAlias(a)
                        
                        labelstack(stackptr) = CLng("&h" & a) - &HC00000
                        stackptr = stackptr + 1
                        i = i + 3
                        j = j - 1
                    Wend
                    
                    ConcatString "[CHOICE" & (b - &H16) & "]" & scriptcode
            
                    ConcatString vbCrLf
                    showadd = True
            
            Case &H3
                
                WriteAddress i
                
                If jismode Then ConcatString jisend
                jismode = False
                
                a = ""
                For r = i + 3 To i + 1 Step -1
                    a = a & FormatEx(Hex(ROM(r)), "00")
                Next
                ConcatString "[JUMP][RLABEL]" & AddNewAlias(a) & vbCrLf
                
                showadd = True
                
                i = i + 3
            
            Case &H17, &HC, &HA
                
                WriteAddress i
                
                If jismode Then ConcatString jisend
                jismode = False
                
                scriptcode = ""
                For r = i + 1 To i + 2
                    scriptcode = scriptcode & "[" & FormatEx(Hex(ROM(r)), "00") & "]"
                Next
                ConcatString "[" & FormatEx(Hex(ROM(i)), "00") & "]" & scriptcode
                
                i = i + 2
            
                showadd = True
                
            Case &H1D
                If jismode Then ConcatString jisend
                jismode = False
                
                scriptcode = ""
                For r = i + 1 To i + 4
                    scriptcode = scriptcode & "[" & FormatEx(Hex(ROM(r)), "00") & "]"
                Next
                ConcatString "[1D]" & scriptcode
                
                i = i + 4
            
            Case &H4
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
            
                lTemp = CLng(ROM(i + 2)) * &H100 + CLng(ROM(i + 1))
                lFlag = lTemp \ 8&
                lBit = lTemp And 7&
                
                a = ""
                For r = i + 5 To i + 3 Step -1
                    a = a & FormatEx(Hex(ROM(r)), "00")
                Next
                
                ConcatString "[TEST FLAG A]" & "&H" & Hex(lFlag) & "," & lBit & "[RLABEL]" & AddNewAlias(a)
                
                i = i + 5
            
                showadd = True
            
            Case &H5
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
            
                lTemp = CLng(ROM(i + 2)) * &H100 + CLng(ROM(i + 1))
                lFlag = lTemp \ 8&
                lBit = lTemp And 7&
                
                ConcatString "[SET FLAG A]" & "&H" & Hex(lFlag) & "," & lBit
                 
                i = i + 2
            
                showadd = True
            
            Case &H6
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
            
                lTemp = CLng(ROM(i + 2)) * &H100 + CLng(ROM(i + 1))
                lFlag = lTemp \ 8&
                lBit = lTemp And 7&
                
                ConcatString "[CLEAR FLAG A]" & "&H" & Hex(lFlag) & "," & lBit
                 
                i = i + 2
            
            
            Case &HF
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
                
                scriptcode = ""
                For r = i + 1 To i + 4
                    scriptcode = scriptcode & "[" & FormatEx(Hex(ROM(r)), "00") & "]"
                Next
                ConcatString "[0F]" & scriptcode
                
                i = i + 4
                
                showadd = True
                
            Case &HE
                If jismode Then ConcatString jisend
                jismode = False
                
                scriptcode = ""
                For r = i + 1 To i + 2
                    scriptcode = scriptcode & "[" & FormatEx(Hex(ROM(r)), "00") & "]"
                Next
                ConcatString "[0E]" & scriptcode
                
                i = i + 2
            
            Case &H16, &H12, &H1F, &HD, &H10, &H11, &H1E, &HB
                ' &h16 & &h12 - used in script 1 & 4
                ' &hB used in script 2
                
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
                
                ConcatString "[" & FormatEx(Hex(ROM(i)), "00") & "]"
            
            Case &H1C
                If jismode Then ConcatString jisend
                jismode = False
                
                WriteAddress i
            
                lTemp = CLng(ROM(i + 2)) * &H100 + CLng(ROM(i + 1))
                lFlag = lTemp \ 8&
                lBit = lTemp And 7&
                
                a = ""
                For r = i + 5 To i + 3 Step -1
                    a = a & FormatEx(Hex(ROM(r)), "00")
                Next
                
                ConcatString "[TEST FLAG B]" & "&H" & Hex(lFlag) & "," & lBit & "[RLABEL]" & AddNewAlias(a)
                
                i = i + 5
            
            Case Else
                Debug.Print "Unknown Code: FF" & FormatEx(Hex(ROM(i)), "00") & " at " & FormatEx(Hex(i), "000000")
            
            End Select
        
        'Process kanji codes
        Case &HFD To &HFE
            
            If Not jismode Then
                jismode = True
                ConcatString jisstart
            End If
            
            ConcatString Mid(ConversionTable(FormatEx(Hex(ROM(i)), "00") & FormatEx(Hex(ROM(i + 1)), "00")).equiv, 4, 2)
            
            i = i + 1
            
        'Process kana/ascii codes
        Case Else
            
            
            If ConversionTable(FormatEx(Hex(ROM(i)), "00")).isJIS Then
                If Not jismode Then
                    jismode = True
                    ConcatString jisstart
                End If
                ConcatString Mid(ConversionTable(FormatEx(Hex(ROM(i)), "00")).equiv, 4, 2)
            Else
                jismode = False
                ConcatString jisend & ConversionTable(FormatEx(Hex(ROM(i)), "00")).equiv
            End If
        
        End Select
        
        If i Mod 128 = 0 Then
            Text1.Text = donetext & "Processing " & scriptfile & "... " & Int((i - startaddr) / (endaddr - startaddr) * 100) & "%"
            DoEvents
        End If
    Next
    
    ConcatString "; ---- " & scriptfile & " ends here ---- " & vbCrLf
    ConcatString ";" & vbCrLf

End Sub

Public Function FormatEx(data As String, format As String)
Dim temp As String
 If Len(data) < Len(format) Then
  temp = Left$(format, Len(format) - Len(data)) & data
 Else
  temp = data
 End If
FormatEx = temp
End Function

Public Function ConcatString(Text As String)
    Mid$(script, scriptptr, Len(Text)) = Text
    scriptptr = scriptptr + Len(Text)
    If scriptptr > maxscriptlen Then
        script = script + Space(maxscriptlen)
        maxscriptlen = maxscriptlen * 2
    End If
End Function
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                    