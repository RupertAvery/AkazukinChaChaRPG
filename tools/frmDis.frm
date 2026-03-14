VERSION 5.00
Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "MSCOMCTL.OCX"
Begin VB.Form Form1 
   BorderStyle     =   1  'Fixed Single
   Caption         =   "Niftly Little Disassembler"
   ClientHeight    =   5355
   ClientLeft      =   150
   ClientTop       =   780
   ClientWidth     =   10230
   LinkTopic       =   "Form1"
   MaxButton       =   0   'False
   MinButton       =   0   'False
   ScaleHeight     =   5355
   ScaleWidth      =   10230
   StartUpPosition =   3  'Windows Default
   Begin VB.Timer Timer1 
      Interval        =   10
      Left            =   5400
      Top             =   3960
   End
   Begin MSComctlLib.TreeView TreeView1 
      Height          =   2535
      Left            =   6120
      TabIndex        =   6
      Top             =   1800
      Visible         =   0   'False
      Width           =   3975
      _ExtentX        =   7011
      _ExtentY        =   4471
      _Version        =   393217
      Style           =   7
      Appearance      =   1
   End
   Begin VB.ListBox List1 
      BeginProperty Font 
         Name            =   "Courier"
         Size            =   9.75
         Charset         =   0
         Weight          =   400
         Underline       =   0   'False
         Italic          =   0   'False
         Strikethrough   =   0   'False
      EndProperty
      Height          =   4545
      Left            =   0
      MultiSelect     =   2  'Extended
      TabIndex        =   5
      Top             =   0
      Width           =   10215
   End
   Begin VB.Frame Frame1 
      Caption         =   "Controls"
      Height          =   735
      Left            =   120
      TabIndex        =   0
      Top             =   4560
      Width           =   10095
      Begin VB.TextBox Text2 
         Height          =   285
         Left            =   240
         TabIndex        =   4
         Text            =   "0"
         Top             =   240
         Width           =   1935
      End
      Begin VB.CommandButton Command1 
         Caption         =   "Disassemble"
         Height          =   285
         Left            =   2160
         TabIndex        =   3
         Top             =   240
         Width           =   1335
      End
      Begin VB.CheckBox Check1 
         Caption         =   "A:16"
         Height          =   285
         Left            =   5040
         Style           =   1  'Graphical
         TabIndex        =   2
         Top             =   240
         Width           =   1335
      End
      Begin VB.CheckBox Check2 
         Caption         =   "XY:16"
         Height          =   285
         Left            =   6480
         Style           =   1  'Graphical
         TabIndex        =   1
         Top             =   240
         Width           =   1335
      End
   End
   Begin VB.Menu mnuFile 
      Caption         =   "&File"
      Begin VB.Menu mnuOpen 
         Caption         =   "&Open"
      End
      Begin VB.Menu mnuExit 
         Caption         =   "E&xit"
      End
   End
   Begin VB.Menu mnuPopup 
      Caption         =   "&Edit"
      Begin VB.Menu mnuCopy 
         Caption         =   "&Copy"
         Shortcut        =   ^C
      End
   End
End
Attribute VB_Name = "Form1"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Dim OpCodes(255) As OPTable
Dim ROM() As Byte
Dim flags As Byte
Dim mFlagSet As Boolean
Dim xFlagSet As Boolean
Dim startcode As Long
Dim Comments As New Collection
Dim stopit As Boolean
Dim stack(1000) As Long
Dim curstack As Long
Dim topaddr As Long

Private Sub Check1_Click()
    mFlagSet = Check1.Value = 1
    If mFlagSet Then Check1.Caption = "A:8" Else Check1.Caption = "A:16"
    Disassemble startcode
End Sub

Private Sub Check2_Click()
    xFlagSet = Check2.Value = 1
    If xFlagSet Then Check2.Caption = "XY:8" Else Check2.Caption = "XY:16"
    Disassemble startcode
End Sub

Private Sub Command1_Click()
    memloc = Replace(Text2.Text, ":", "")
    memloc = Replace(memloc, "$", "")
    memloc = Replace(memloc, "/", "")
    
    startcode = CLng("&H" & memloc)
    Disassemble startcode
End Sub

Private Sub Form_Load()
Dim temps() As String
Dim location As String
Dim codelength As Long

    Open App.Path & "\222.txt" For Input As 1
    While Not EOF(1)
        Line Input #1, temp
        temps = Split(temp, vbTab)
        With OpCodes(temps(0))
            .Mnemonic = temps(1)
            .Prefix = temps(2)
            .Suffix = temps(3)
            .Bytes = temps(4)
            If UBound(temps) = 5 Then
                If Trim(temps(5)) <> "" Then .ExpandM = True Else Stop
            End If
            
            If UBound(temps) = 6 Then
                If Trim(temps(6)) <> "" Then .ExpandX = True Else Stop
            End If
        End With
    Wend
    Close
   
    If Dir(App.Path & "\aka.cmt") <> "" Then
        Open App.Path & "\aka.cmt" For Input As 1
        While Not EOF(1)
            Input #1, location
            Input #1, sComment
            Comments.Add sComment, location
        Wend
        Close
    End If
    
    Open App.Path & "\..\rom\Akazukin Cha Cha (J).smc" For Binary As 1
    'Open App.Path & "\..\rom\Super UFO Pro-8 V8.8c BIOS.smc" For Binary As 1
    ReDim ROM(LOF(1))
    Get #1, , ROM
    Close
    
    For i = 0 To UBound(ROM) - 1
        If ROM(i) = 6 And ROM(i + 1) = 0 Then
            If ROM(i + 4) = &HC2 Then
                Debug.Print Hex(i) & " : " & Hex(CLng(ROM(i + 4)) * 65536 + CLng(ROM(i + 3)) * 256 + CLng(ROM(i + 2)))
            End If
        End If
    Next
    
    

    startcode = &H8021&
    startcode = &H4DF98
    Disassemble startcode

End Sub

Public Sub Analyze()
Dim PC As Long
    'Get Reset vector (for LOROM only right now)
    PC = CLng(ROM(&HFFFD&)) * 256 + ROM(&HFFFC&)
    
    Do While True
    With OpCodes(ROM(PC))
        mbytes = .Bytes
            
        Select Case ROM(PC)
        Case &HC2           'REP
            flags = flags And Not ROM(i + 1)
            mFlagSet = (flags And &H20) = &H20
            xFlagSet = (flags And &H10) = &H10
            
        Case &HE2           'SEP
            flags = flags Or ROM(i + 1)
            mFlagSet = (flags And &H20) = &H20
            xFlagSet = (flags And &H10) = &H10
        'Case &H4C, &H5C, &H6C, &H7C, &HDC
        
        Case &H5C            'JMP
            TreeView1.Nodes.Add , , , "JMP " & Hex(CLng(ROM(PC + 2)) * 256 + CLng(ROM(PC + 1)))
            PC = CLng(ROM(PC + 2)) * 256 + CLng(ROM(PC + 1))
            PC = PC - mbytes
        
        'Case &H22, &H20, &HFC
        Case &H22            'JSR
            TreeView1.Nodes.Add , , , "JSR " & Hex(CLng(ROM(PC + 2)) * 256 + CLng(ROM(PC + 1)))
            stack(curstack) = PC + 3
            curstack = curstack + 1
'            PC = CLng(ROM(PC + 2)) * 256 + CLng(ROM(PC + 1))
'            PC = PC - mbytes
'
        Case &H60            'RTS
            curstack = curstack - 1
            PC = stack(curstack)
            'PC = PC - mbytes
            
        End Select
        
        If .ExpandM And Not mFlagSet Then mbytes = mbytes + 1
        If .ExpandX And Not xFlagSet Then mbytes = mbytes + 1
        Debug.Print PC
        If mbytes > 1 Then
            Select Case ROM(PC)
            Case &H90, &HB0, &HF0, &HD0, &H30, &H10, &H50, &H70
                operand = FormatEx(Hex(ROM(i + 1)), "00") & " [$" & FormatEx(Hex(i + mbytes + ROM(i + 1)), "0000") & operand & "]"
                ops = ops & FormatEx(Hex(ROM(i + 1)), "00") & " "
            Case Else
                For j = i + 1 To i + mbytes - 1
                    operand = FormatEx(Hex(ROM(j)), "00") & operand
                    ops = ops & FormatEx(Hex(ROM(j)), "00") & " "
                Next
            End Select
            'operand = "$" & operand
        End If
        
        PC = PC + mbytes
        'disasm = disasm & FormatEx(Hex(i), "000000") & vbTab & .Mnemonic & " " & .Prefix & operand & .Suffix
        
        'hexcodes = FormatEx(Hex(ROM(PC)), "00") & " " & ops
        'realaddr = FormatEx(Hex(ConvertAddress(PC, 1)), "000000")
        'disasm = disasm & "$" & Left(realaddr, 2) & "/" & Right(realaddr, 4) & ":" & Space(1) & hexcodes & Space(13 - Len(hexcodes)) & .Mnemonic & " " & .Prefix & operand & .Suffix

        DoEvents
        If stopit Then Exit Do
    End With
    Loop

End Sub

Public Sub Disassemble(ByVal start As Long, Optional ByVal length As Long = 300, Optional ByVal raw As Boolean)
Dim i As Long
Dim temp As String
Dim temps() As String

    topaddr = start
    
    'If LOROM Then
    start = UnConvertAddress(start, 1)
    'End If
    
    i = start
    
    If i < 0 Or i > UBound(ROM) Then Exit Sub
    
    'mFlagSet = Check1.Value = 1
    'xFlagSet = Check2.Value = 1
    
    temp = ""
    While i < start + length
        disasm = ""
        operand = ""
        ops = ""
        skipline = False
        hexcodes = ""
        cmt = ""
        With OpCodes(ROM(i))
            If Not raw Then
                
                Select Case ROM(i)
                Case &HC2           'REP
                    flags = flags And Not ROM(i + 1)
                    mFlagSet = (flags And &H20) = &H20
                    xFlagSet = (flags And &H10) = &H10
                Case &HE2           'SEP
                    flags = flags Or ROM(i + 1)
                    mFlagSet = (flags And &H20) = &H20
                    xFlagSet = (flags And &H10) = &H10
                Case &H60, &H6B
                    skipline = True
                End Select
                
                mbytes = .Bytes
            
                If .ExpandM And Not mFlagSet Then mbytes = mbytes + 1
                If .ExpandX And Not xFlagSet Then mbytes = mbytes + 1
                
                If mbytes > 1 Then
                    If mbytes > 4 Then Stop
                    
                    Select Case ROM(i)
                    Case &H90, &HB0, &HF0, &HD0, &H30, &H10, &H50, &H70
                        Dim reladd As Long
                        
                        If ROM(i + 1) > 128 Then
                            reladd = i + mbytes + ROM(i + 1) - 256
                        Else
                            reladd = i + mbytes + ROM(i + 1)
                        End If
                        
                        operand = FormatEx(Hex(ROM(i + 1)), "00") & " [$" & FormatEx(Hex(ConvertAddress(reladd, 1)), "0000") & operand & "]"
                        ops = ops & FormatEx(Hex(ROM(i + 1)), "00") & " "
                    Case Else
                        For j = i + 1 To i + mbytes - 1
                            operand = FormatEx(Hex(ROM(j)), "00") & operand
                            ops = ops & FormatEx(Hex(ROM(j)), "00") & " "
                        Next
                    End Select
                    operand = "$" & operand
                End If
                
                'disasm = disasm & FormatEx(Hex(i), "000000") & vbTab & .Mnemonic & " " & .Prefix & operand & .Suffix
                
                hexcodes = FormatEx(Hex(ROM(i)), "00") & " " & ops
                
                realaddr = FormatEx(Hex(ConvertAddress(i, 0)), "000000")
                disasm = disasm & "$" & Left(realaddr, 2) & "/" & Right(realaddr, 4) & ":" & Space(1) & hexcodes & Space(13 - Len(hexcodes)) & .Mnemonic & " " & .Prefix & operand & .Suffix

            Else
                mbytes = length
                
                For j = i To i + mbytes - 1
                    hexcodes = hexcodes & FormatEx(Hex(ROM(j)), "00") & " "
                Next
                
                realaddr = FormatEx(Hex(ConvertAddress(i, 0)), "000000")
                disasm = disasm & "$" & Left(realaddr, 2) & "/" & Right(realaddr, 4) & ":" & Space(1) & hexcodes
            
            End If

        End With
        
        On Error Resume Next
        cmt = Space(50 - Len(disasm)) & ";" & Comments(Hex(ConvertAddress(i, 1)))
        On Error GoTo 0
        
        temp = temp & disasm & cmt & vbCrLf
        If skipline Then temp = temp & vbCrLf
        i = i + mbytes
    
    Wend
    
    List1.Clear
    temps = Split(temp, vbCrLf)
    For i = 0 To UBound(temps)
        List1.AddItem temps(i)
    Next
End Sub


Public Function ConvertAddress(ByVal address As Long, ByVal mode As Integer) As Long
Dim tempaddress As Long
Dim bank As Long
Dim memloc As Long
        
    Select Case mode
    Case 0  ' LOROM
        If address < 2097152 Then
            bank = (address \ &H10000) * 2
            bank = bank + (address And &H8000&) \ &H8000&
            tempaddress = (address And &H7FFF&) + &H8000&
            tempaddress = tempaddress + bank * &H10000
        Else
            Stop
        End If
        
    Case 1  'HIROM
        tempaddress = address + &HC00000
    End Select

    ConvertAddress = tempaddress
End Function

Public Function UnConvertAddress(ByVal address As Long, ByVal mode As Integer) As Long
Dim tempaddress

    Select Case mode
    Case 0
        If address >= &H400000 Then
            
        Else
        
            tempaddress = address And &H3FFFFF
            
            tempaddress = ((tempaddress / 2) And &HFF0000) Or (address And &HFFFF&)
            
            If (address And &H10000) = 0 Then
                tempaddress = tempaddress And &HFF7FFF
            End If
              
        End If
    Case 1
        tempaddress = address And &H3FFFFF
    
    End Select

    UnConvertAddress = tempaddress
End Function


Public Function FormatEx(data As String, format As String)
Dim temp As String
 If Len(data) < Len(format) Then
  temp = Left$(format, Len(format) - Len(data)) & data
 Else
  temp = data
 End If
FormatEx = temp
End Function

Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
    Select Case KeyCode
    Case vbKeyUp
        startcode = startcode - 1
        Disassemble startcode
    Case vbKeyDown
        startcode = startcode + 1
        Disassemble startcode
    End Select
End Sub

Private Sub Form_Unload(Cancel As Integer)
    stopit = True
End Sub

Private Sub List1_DblClick()
    If List1.ListIndex > -1 Then
        sel = List1.List(List1.ListIndex)
        jmp = InStr(1, sel, " [$")
        If jmp > 1 Then
            jmploc = "&H" & Mid(sel, jmp + 3, InStr(jmp + 3, sel, "]") - jmp - 3)
            startcode = CLng(jmploc)
            Disassemble startcode
        End If
        
        
    End If
End Sub

Private Sub List1_KeyDown(KeyCode As Integer, Shift As Integer)
    If KeyCode = vbKeyUp Then
        If List1.ListIndex = 0 Then
            topaddr = topaddr - 1
            Disassemble topaddr
        End If
    End If
End Sub

Private Sub List1_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
    If Button = 2 Then
        PopupMenu mnuPopup
    End If
End Sub

Private Sub mnuCopy_Click()
Dim temp As String
    temp = ""
    Clipboard.Clear
    For i = 0 To List1.ListCount - 1
        If List1.Selected(i) Then
            temp = temp & List1.List(i) & vbCrLf
        End If
    Next
    Clipboard.SetText temp
End Sub

                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       