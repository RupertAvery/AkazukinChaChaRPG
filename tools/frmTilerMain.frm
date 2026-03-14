VERSION 5.00
Object = "{F9043C88-F6F2-101A-A3C9-08002B2F49FB}#1.2#0"; "comdlg32.ocx"
Begin VB.Form frmMain 
   Caption         =   "ACC Tiler"
   ClientHeight    =   8085
   ClientLeft      =   165
   ClientTop       =   855
   ClientWidth     =   11715
   LinkTopic       =   "Form1"
   ScaleHeight     =   8085
   ScaleWidth      =   11715
   StartUpPosition =   3  'Windows Default
   Begin MSComDlg.CommonDialog CommonDialog1 
      Left            =   120
      Top             =   480
      _ExtentX        =   847
      _ExtentY        =   847
      _Version        =   393216
   End
   Begin VB.PictureBox Picture2 
      Appearance      =   0  'Flat
      AutoRedraw      =   -1  'True
      BackColor       =   &H80000003&
      BorderStyle     =   0  'None
      Enabled         =   0   'False
      ForeColor       =   &H80000008&
      Height          =   7680
      Left            =   3960
      ScaleHeight     =   512
      ScaleMode       =   3  'Pixel
      ScaleWidth      =   512
      TabIndex        =   1
      Top             =   360
      Width           =   7680
   End
   Begin VB.CheckBox chkFlipV 
      Caption         =   "Flip Vertical"
      Enabled         =   0   'False
      Height          =   255
      Left            =   10440
      TabIndex        =   3
      Top             =   0
      Width           =   1215
   End
   Begin VB.CheckBox chkFlipH 
      Caption         =   "Flip Horizontal"
      Enabled         =   0   'False
      Height          =   255
      Left            =   8880
      TabIndex        =   2
      Top             =   0
      Width           =   1455
   End
   Begin VB.PictureBox Picture1 
      Appearance      =   0  'Flat
      AutoRedraw      =   -1  'True
      BackColor       =   &H80000003&
      BorderStyle     =   0  'None
      Enabled         =   0   'False
      ForeColor       =   &H80000008&
      Height          =   7680
      Left            =   0
      ScaleHeight     =   512
      ScaleMode       =   3  'Pixel
      ScaleWidth      =   256
      TabIndex        =   0
      Top             =   360
      Width           =   3840
   End
   Begin VB.Label Label4 
      BackStyle       =   0  'Transparent
      Caption         =   "(00h)"
      Height          =   255
      Left            =   2040
      TabIndex        =   7
      Top             =   0
      Width           =   1695
   End
   Begin VB.Label Label3 
      BackStyle       =   0  'Transparent
      Caption         =   "(00000h) (00h) (00h)"
      Height          =   255
      Left            =   6240
      TabIndex        =   6
      Top             =   0
      Width           =   2535
   End
   Begin VB.Label Label2 
      BackStyle       =   0  'Transparent
      Caption         =   "Tile Layout"
      Height          =   255
      Left            =   3960
      TabIndex        =   5
      Top             =   0
      Width           =   1935
   End
   Begin VB.Label Label1 
      BackStyle       =   0  'Transparent
      Caption         =   "Tile GFX (E0000h)"
      Height          =   255
      Left            =   0
      TabIndex        =   4
      Top             =   0
      Width           =   1935
   End
   Begin VB.Menu mnuFile 
      Caption         =   "&File"
      Begin VB.Menu mnuFileOpen 
         Caption         =   "&Open"
      End
      Begin VB.Menu mnuFileSave 
         Caption         =   "&Save"
         Enabled         =   0   'False
      End
      Begin VB.Menu mnuSaveAs 
         Caption         =   "Save &As"
         Enabled         =   0   'False
      End
      Begin VB.Menu mnuFileSep 
         Caption         =   "-"
      End
      Begin VB.Menu mnuExit 
         Caption         =   "E&xit"
      End
   End
End
Attribute VB_Name = "frmMain"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Dim Swatch As CMemoryDC
Dim Rom() As Byte
Dim offset As Long
Dim col As Long
Dim lut(4) As Long
Dim page(64, 64) As Byte
Dim attr(64, 64) As Byte
Dim ptr As Long
Dim bShowAttr As Boolean
Dim charClipbrd As Byte
Dim attrClipbrd As Byte
Dim PageWidth As Long

Private Const APP_NAME = "ACC Tiler"

Private Sub UpdateStatus()
    Me.Caption = APP_NAME & " - " & CommonDialog1.FileTitle & "*"
End Sub

Private Sub chkFlipH_Click()
    If chkFlipH.Value = 0 Then
        Rom(ptr + 1) = Rom(ptr + 1) And Not &H40
    Else
        Rom(ptr + 1) = Rom(ptr + 1) Or &H40
    End If
    
    ReadPage offset
    UpdateStatus
End Sub

Private Sub chkFlipV_Click()
    If chkFlipV.Value = 0 Then
        Rom(ptr + 1) = Rom(ptr + 1) And Not &H80
    Else
        Rom(ptr + 1) = Rom(ptr + 1) Or &H80
    End If
    
    ReadPage offset
    UpdateStatus
End Sub

Private Sub ReadPage(offset As Long)
Dim i As Long
Dim j As Long
Dim fv As Long
Dim fh As Long
Dim offx As Long
Dim offy As Long
Dim offv As Long
Dim dblBuffer As New CMemoryDC
Dim s As String
    
    Picture2.Cls
    
    For i = 0 To 31
        For j = 0 To PageWidth - 1
            page(j, i) = Rom(offset + j * 2 + i * PageWidth * 2)
            attr(j, i) = Rom(offset + j * 2 + 1 + i * PageWidth * 2)
        Next
    Next
    
    Dim sval As String
    
    fh = 1
    fv = 1
    
    dblBuffer.Height = 512
    dblBuffer.Width = 512
    
    SetBkMode dblBuffer.hdc, 0&
    
    For i = 0 To 31
        For j = 0 To 31
            If (attr(j, i) And &H40) = &H40 Then fh = -1 Else fh = 1
            If (attr(j, i) And &H80) = &H80 Then fv = -1 Else fv = 1
            If fv = -1 Then offy = 7 Else offy = 0
            If fh = -1 Then offx = 7 Else offx = 0
            
            offv = attr(j, i) And &H3
            offv = (offv - 1) * 16
            If offv < 0 Then offv = 0
            
            StretchBlt dblBuffer.hdc, offx + j * 8, offy + i * 8, fh * 8, fv * 8, Swatch.hdc, (page(j, i) Mod 16) * 8, offv * 8 + (page(j, i) \ 16) * 8, 8, 8, SRCCOPY
            
            If bShowAttr Then
                sval = Hex(attr(j, i))
                SetTextColor dblBuffer.hdc, RGB(255, 255, 255)
                TextOut dblBuffer.hdc, j * 16, i * 16, sval, Len(sval)
                
                SetTextColor dblBuffer.hdc, RGB(0, 0, 0)
                TextOut dblBuffer.hdc, j * 16 + 1, i * 16 + 1, sval, Len(sval)
            End If
        Next
    Next
    
    ' so slow!
    StretchBlt Picture2.hdc, 0, 0, 512, 512, dblBuffer.hdc, 0, 0, 256, 256, SRCCOPY
    
    Set dblBuffer = Nothing
    
    Label2.Caption = "Tile Layout (" & Hex(offset) & "h)"
    
    Picture2.Refresh
End Sub

Private Sub PageUp()
    offset = offset - PageWidth * 2 * 32
    ReadPage offset
End Sub

Private Sub PageDown()
    offset = offset + PageWidth * 2 * 32
    ReadPage offset
End Sub

Private Sub LineUp()
    offset = offset - PageWidth * 2
    ReadPage offset
End Sub

Private Sub LineDown()
    offset = offset + PageWidth * 2
    ReadPage offset
End Sub

Private Sub CharUp()
    offset = offset - 2
    ReadPage offset
End Sub

Private Sub CharDown()
    offset = offset + 2
    ReadPage offset
End Sub

Private Sub OpenFile(filename As String)
    Open filename For Binary As 1
    ReDim Rom(LOF(1) - 1)
    Get #1, , Rom
    Close 1

    For k = 0 To 512
        offset = &HE0000 + k * 16
        For j = 0 To 15 Step 2
            For i = 0 To 7
                col = ((Rom(offset + j) \ (2 ^ i)) And &H1) * 2
                col = col + ((Rom(offset + j + 1) \ (2 ^ i)) And &H1)
                Swatch.PixelColor(8 * (k Mod 16) + (7 - i), 8 * (k \ 16) + (j \ 2)) = lut(col)
            Next
        Next
    Next
    
   StretchBlt Picture1.hdc, 0, 0, Picture1.Width \ 15, Picture1.Height \ 15, Swatch.hdc, 0, 0, 128, 256, SRCCOPY

   Picture1.Refresh
    
   offset = &H74014
   PageWidth = 32
   
   'offset = &HAB2C&
   'PageWidth = 9
   
   ReadPage offset
End Sub

Private Sub Form_Load()
    Set Swatch = New CMemoryDC
    Swatch.Width = 128
    Swatch.Height = 256
    
    lut(0) = RGB(0, 0, 0)
    lut(1) = RGB(0, 255, 0)
    lut(2) = RGB(0, 0, 255)
    lut(3) = RGB(255, 255, 255)
    
    Me.Caption = APP_NAME
    
End Sub

Private Sub mnuExit_Click()
    Unload Me
End Sub

Private Sub mnuFileOpen_Click()
On Error GoTo err_open
    With CommonDialog1
        .CancelError = True
        .Filter = "SMC file|*.smc|All files|*.*"
        .ShowOpen
        OpenFile .filename
        ptr = 0
        Me.Caption = APP_NAME & " - " & .FileTitle
        mnuFileSave.Enabled = True
        mnuSaveAs.Enabled = True
        
        Picture1.Enabled = True
        Picture2.Enabled = True
        
        chkFlipH.Enabled = True
        chkFlipV.Enabled = True
        
    End With
    Exit Sub
err_open:
End Sub

Private Sub mnuFileSave_Click()
    If MsgBox("Are you sure you want to overwrite """ & CommonDialog1.FileTitle & """?", vbQuestion + vbYesNo + vbDefaultButton2, APP_NAME) = vbYes Then
        Open CommonDialog1.filename For Binary As 1
        Put #1, , Rom
        Close 1
        Me.Caption = APP_NAME & " - " & CommonDialog1.FileTitle
    End If
End Sub

Private Sub mnuSaveAs_Click()
On Error GoTo err_save
    With CommonDialog1
        .CancelError = True
        .Filter = "SMC file|*.smc|All files|*.*"
        .ShowSave
        Open CommonDialog1.filename For Binary As 1
        Put #1, , Rom
        Close 1
        Me.Caption = APP_NAME & " - " & .FileTitle
    End With
    Exit Sub
err_save:
    
End Sub

Private Sub Picture1_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
    If Button = 1 Then
        Label4.Caption = "(" & Hex((X \ 16 + (Y \ 16) * 16)) & "h)"
        
        StretchBlt Picture1.hdc, 0, 0, Picture1.Width \ 15, Picture1.Height \ 15, Swatch.hdc, 0, 0, 128, 256, SRCCOPY
        Picture1.Line ((X \ 16) * 16, (Y \ 16) * 16)-((X \ 16) * 16 + 16, ((Y + 16) \ 16) * 16), RGB(255, 255, 0), B
        Picture1.Refresh
        
        If ptr > 0 Then
            Rom(ptr) = (X \ 16 + (Y \ 16) * 16) And &HFF
            If (X \ 16 + (Y \ 16) * 16) > &HFF Then
                Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
                Rom(ptr + 1) = Rom(ptr + 1) Or &H2
            Else
                Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
                Rom(ptr + 1) = Rom(ptr + 1) Or &H1
            End If
            
            ReadPage offset
            If Shift = vbShiftMask Then ptr = ptr + 2
        End If
        
        
    End If
End Sub

Private Sub Picture1_MouseMove(Button As Integer, Shift As Integer, X As Single, Y As Single)
    If Button = 1 Then
        Label4.Caption = "(" & Hex((X \ 16 + (Y \ 16) * 16)) & "h)"
        StretchBlt Picture1.hdc, 0, 0, Picture1.Width \ 15, Picture1.Height \ 15, Swatch.hdc, 0, 0, 128, 256, SRCCOPY
        Picture1.Line ((X \ 16) * 16, (Y \ 16) * 16)-((X \ 16) * 16 + 16, ((Y + 16) \ 16) * 16), RGB(255, 255, 0), B
        Picture1.Refresh
    End If
End Sub

Private Sub Picture2_KeyDown(KeyCode As Integer, Shift As Integer)
    Select Case Shift
    Case vbShiftMask Or vbCtrlMask
        Select Case KeyCode
        Case vbKeyC
            charClipbrd = Rom(ptr)
            
        Case vbKeyV
            Rom(ptr) = charClipbrd
            ReadPage offset
        
        End Select
        
    Case vbAltMask Or vbCtrlMask
        Select Case KeyCode
        Case vbKeyC
            attrClipbrd = Rom(ptr + 1)
            
        Case vbKeyV
            Rom(ptr + 1) = attrClipbrd
            ReadPage offset
            UpdateStatus
        
        End Select
        
    Case vbShiftMask
        Select Case KeyCode
        Case vbKeyA To vbKeyZ
            Rom(ptr) = KeyCode - 64 + &H5A
            Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
            Rom(ptr + 1) = Rom(ptr + 1) Or &H1
            
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        Case vbKeySpace
            Rom(ptr) = &H0
            Rom(ptr + 1) = &H38
            
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        'Case vbKey0 To vbKey9
        '    Rom(ptr) = KeyCode - 47 + &H50
        '    Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
        '    Rom(ptr + 1) = Rom(ptr + 1) Or &H1
       '
       '     ptr = ptr + 2
       '     ReadPage offset
        
        End Select
    
    Case vbCtrlMask
        Select Case KeyCode
        Case vbKeySpace
            Rom(ptr + 1) = &H38
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        Case vbKeyC
            charClipbrd = Rom(ptr)
            attrClipbrd = Rom(ptr + 1)
            
        Case vbKeyV
            Rom(ptr) = charClipbrd
            Rom(ptr + 1) = attrClipbrd
            ReadPage offset
            UpdateStatus
            
        'Case vbKey0 To vbKey9
        '    Rom(ptr) = KeyCode - 47 + &H50
        '    Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
        '    Rom(ptr + 1) = Rom(ptr + 1) Or &H1
       '
       '     ptr = ptr + 2
       '     ReadPage offset
        
        End Select
    
    Case Else
        Select Case KeyCode
        Case vbKeyF4
            bShowAttr = Not bShowAttr
            ReadPage offset
        
        Case vbKeyF5
            chkFlipH_Click
            UpdateStatus
        
        Case vbKeyF6
            chkFlipV_Click
            UpdateStatus
            
        Case vbKeyA To vbKeyZ
            Rom(ptr) = KeyCode - 65 + &H80
            Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
            Rom(ptr + 1) = Rom(ptr + 1) Or &H1
            
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        Case vbKey0 To vbKey9
            Rom(ptr) = KeyCode - 47 + &H50
            Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
            Rom(ptr + 1) = Rom(ptr + 1) Or &H1
        
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        
        Case vbKeySpace
            Rom(ptr) = &H50
            Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
            Rom(ptr + 1) = Rom(ptr + 1) Or &H1
            
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
        
        Case vbKeyBack
            
            Rom(ptr) = &H50
            Rom(ptr + 1) = Rom(ptr + 1) And Not &H3
            Rom(ptr + 1) = Rom(ptr + 1) Or &H1
        
            ptr = ptr - 2
        
            ReadPage offset
            UpdateStatus
        
        Case vbKeyDelete
            Rom(ptr) = &H0
            Rom(ptr + 1) = &H30
            ptr = ptr + 2
            ReadPage offset
            UpdateStatus
            
        Case vbKeyPageUp
            PageUp
        
        Case vbKeyPageDown
            PageDown
            
        Case vbKeyUp
            LineUp
            
        Case vbKeyDown
            LineDown
            
        Case vbKeyLeft
            CharUp
            
        Case vbKeyRight
            CharDown
        
        Case vbKeyF11
            PageWidth = PageWidth - 1
            ReadPage offset
        
        Case vbKeyF12
            PageWidth = PageWidth + 1
            ReadPage offset
            
        End Select
    End Select
End Sub

Private Sub Picture2_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
    If Button = 1 Then
        If X \ 16 > PageWidth - 1 Then Exit Sub
        
        ptr = offset + ((X \ 16 + (Y \ 16) * PageWidth)) * 2
        
        
        Label3.Caption = "(" & Hex(ptr) & "h) (" & Hex(Rom(ptr)) & "h) (" & Hex(Rom(ptr + 1)) & "h)"
        
        pattr = Rom(ptr + 1)
        If (pattr And &H40) = &H40 Then chkFlipH.Value = 1 Else chkFlipH.Value = 0
        If (pattr And &H80) = &H80 Then chkFlipV.Value = 1 Else chkFlipV.Value = 0
                
        ReadPage offset
        
        Picture2.Line ((X \ 16) * 16, (Y \ 16) * 16)-((X \ 16) * 16 + 16, ((Y + 16) \ 16) * 16), RGB(255, 255, 0), B
        Picture2.Refresh
    End If
End Sub

Private Sub Picture2_MouseMove(Button As Integer, Shift As Integer, X As Single, Y As Single)
    If Button = 1 Then
        If X \ 16 > PageWidth - 1 Then Exit Sub
        
        ReadPage offset
        ptr = offset + ((X \ 16 + (Y \ 16) * PageWidth)) * 2
        
        Label3.Caption = "(" & Hex(ptr) & "h) (" & Hex(Rom(ptr)) & "h) (" & Hex(Rom(ptr + 1)) & "h)"
        
        Picture2.Line ((X \ 16) * 16, (Y \ 16) * 16)-((X \ 16) * 16 + 16, ((Y + 16) \ 16) * 16), RGB(255, 255, 0), B
        Picture2.Refresh
    End If
End Sub
                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            