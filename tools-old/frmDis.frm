VERSION 5.00
Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "mscomctl.ocx"
Begin VB.Form Form1 
   BorderStyle     =   1  'Fixed Single
   Caption         =   "Niftly Little Disassembler"
   ClientHeight    =   5355
   ClientLeft      =   150
   ClientTop       =   840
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
    startcode = CLng("&H" & Text2.Text)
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
    
    'Open App.Path & "\Akazukin Cha Cha (J).smc" For Binary As 1
    Open App.Path & "\..\rom\aka.smc" For Binary As 1
    ReDim ROM(LOF(1))
    Get #1, , ROM
    Close

    startcode = &H8592&
    Disassemble startcode

'    Open App.Path & "\cha_hack.ips" For Binary As 1
'    ReDim ROM(LOF(1))
'    Get #1, , ROM
'    Close
'
'    Me.Show
'
'    i = 5
'    Do While i + 5 < UBound(ROM)
'        List1.AddItem Hex(CLng(ROM(i + 2)) + CLng(ROM(i + 1)) * 256& + CLng(ROM(i)) * 65536)
'        codelength = CLng(ROM(i + 4)) + CLng(ROM(i + 3)) * 256&
'        Disassemble i + 5, codelength
'        i = i + codelength + 5
'        DoEvents
'    Loop

    'startcode = &H457C&
    'Disassemble startcode, True, 7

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

Public Sub Disassemble(start As Long, Optional length As Long = 300, Optional raw As Boolean)
Dim i As Long
Dim temp As String
Dim temps() As String

    i = start
    
    Text2.Text = Hex(i)
    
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
                Case &H60
                    skipline = True
                End Select
                
                mbytes = .Bytes
            
                If .ExpandM And Not mFlagSet Then mbytes = mbytes + 1
                If .ExpandX And Not xFlagSet Then mbytes = mbytes + 1
                
                If mbytes > 1 Then
                    Select Case ROM(i)
                    Case &H90, &HB0, &HF0, &HD0, &H30, &H10, &H50, &H70
                        operand = FormatEx(Hex(ROM(i + 1)), "00") & " [$" & FormatEx(Hex(i + mbytes + ROM(i + 1)), "0000") & operand & "]"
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
                
                realaddr = FormatEx(Hex(ConvertAddress(i, 1)), "000000")
                disasm = disasm & "$" & Left(realaddr, 2) & "/" & Right(realaddr, 4) & ":" & Space(1) & hexcodes & Space(13 - Len(hexcodes)) & .Mnemonic & " " & .Prefix & operand & .Suffix

            Else
                mbytes = length
                
                For j = i To i + mbytes - 1
                    hexcodes = hexcodes & FormatEx(Hex(ROM(j)), "00") & " "
                Next
                
                realaddr = FormatEx(Hex(ConvertAddress(i, 1)), "000000")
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

Public Function ConvertAddress(address As Long, mode As Integer)
Dim tempaddress
Dim chunk As Long
Dim memloc As Long

    Select Case mode
    Case 0
        chunk = Int(address / &H8000&)
        memloc = address Mod &H8000&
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
            tempaddress = address
        End Select
    Case 1
        tempaddress = address + &HC00000
    End Select

    ConvertAddress = tempaddress
End Function

Public Function ConvertAddress2(address As Long, mode As Integer)
Dim tempaddress
Dim chunk As Long
Dim memloc As Long

    Select Case mode
    Case 0
        'chunk = Int(address / &H8000&)
        'memloc = address Mod &H8000&
        'Select Case chunk
        'Case 0 To 63
        '    tempaddress = (bank * &H1000) + memloc + &H8000&
        'Case 64 To 124
        '    If chunk Mod 2 = 0 Then
        '        tempaddress = (64 + chunk / 2 * &H1000) + memloc
        '    Else
        '        tempaddress = (64 + chunk / 2 * &H1000) + memloc + &H8000&
        '    End If
        'Case Else
        '    tempaddress = address
        'End Select
    Case 1
        tempaddress = address - &HC00000
    End Select

    ConvertAddress2 = tempaddress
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

'Private Sub Timer1_Timer()
    'Timer1.Enabled = False
    'Analyze
'End Sub
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               