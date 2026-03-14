VERSION 5.00
Begin VB.Form frmChaCha 
   BorderStyle     =   3  'Fixed Dialog
   Caption         =   "Cha Cha Editor"
   ClientHeight    =   3900
   ClientLeft      =   1635
   ClientTop       =   1230
   ClientWidth     =   4980
   LinkTopic       =   "Form1"
   MaxButton       =   0   'False
   MinButton       =   0   'False
   ScaleHeight     =   3900
   ScaleWidth      =   4980
   Begin VB.Frame Frame3 
      Height          =   2175
      Left            =   2280
      TabIndex        =   8
      Top             =   0
      Width           =   2175
      Begin VB.TextBox txtCode 
         Height          =   285
         Left            =   1200
         TabIndex        =   10
         Top             =   1320
         Width           =   855
      End
      Begin VB.TextBox txtEquiv 
         Height          =   285
         Left            =   1200
         TabIndex        =   9
         Top             =   1680
         Width           =   855
      End
      Begin VB.Label Label1 
         BackStyle       =   0  'Transparent
         Caption         =   "JIS Code"
         Height          =   255
         Left            =   240
         TabIndex        =   12
         Top             =   1680
         Width           =   855
      End
      Begin VB.Label Label2 
         BackStyle       =   0  'Transparent
         Caption         =   "Script Code"
         Height          =   255
         Left            =   240
         TabIndex        =   11
         Top             =   1320
         Width           =   975
      End
   End
   Begin VB.Frame Frame2 
      Caption         =   "Options"
      Height          =   735
      Left            =   120
      TabIndex        =   5
      Top             =   3120
      Width           =   4455
      Begin VB.CommandButton cmdConvertJIS 
         Caption         =   "Convert JIS Codes"
         Height          =   375
         Left            =   240
         TabIndex        =   7
         Top             =   240
         Width           =   1935
      End
      Begin VB.CommandButton cmdSave 
         Caption         =   "Save"
         Height          =   375
         Left            =   2280
         TabIndex        =   6
         Top             =   240
         Width           =   2055
      End
   End
   Begin VB.Frame Frame1 
      Caption         =   "Goto"
      Height          =   735
      Left            =   120
      TabIndex        =   2
      Top             =   2280
      Width           =   4455
      Begin VB.CommandButton cmdKanji 
         Caption         =   "Kanji"
         Height          =   375
         Left            =   240
         TabIndex        =   4
         Top             =   240
         Width           =   1215
      End
      Begin VB.CommandButton cmdNormal 
         Caption         =   "Kana"
         Height          =   375
         Left            =   1560
         TabIndex        =   3
         Top             =   240
         Width           =   1335
      End
   End
   Begin VB.VScrollBar VScroll1 
      Height          =   3735
      Left            =   4680
      Max             =   1010
      TabIndex        =   1
      Top             =   120
      Width           =   255
   End
   Begin VB.PictureBox Picture1 
      AutoRedraw      =   -1  'True
      Height          =   2040
      Left            =   120
      ScaleHeight     =   132
      ScaleMode       =   3  'Pixel
      ScaleWidth      =   132
      TabIndex        =   0
      Top             =   120
      Width           =   2040
   End
End
Attribute VB_Name = "frmChaCha"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
Dim tempMemDC As CMemoryDC

Private Type TableEntry
    code As String
    equiv As String
End Type

Dim Table() As TableEntry

Private Sub ReadTable()
Dim temp As String
Dim i As Long



    Open "akazukin cha cha (J).tbl" For Input As 1
    While Not EOF(1)
        ReDim Preserve Table(i)
        Line Input #1, temp
        splitter = InStr(1, temp, "=")
        Table(i).code = Mid(temp, 1, splitter - 1)
        Table(i).equiv = Mid(temp, splitter + 1, Len(temp) - splitter + 1)
        i = i + 1
    Wend
    Close
End Sub

Private Sub WriteTable()
Dim temp As String
Dim temper() As String
Dim i As Long

    Open "akazukin cha cha (J).tbl" For Output As 1
    For i = 0 To UBound(Table)
        Print #1, Table(i).code & "=" & Table(i).equiv
    Next
    Close
End Sub

Private Sub RemoveEntry(n As Long)
    For i = n To UBound(Table) - 1
        Table(n) = Table(n + 1)
    Next
    ReDim Preserve Table(UBound(Table) - 1)
End Sub

Private Sub cmdConvertJIS_Click()
Dim JIS As String
    For i = 0 To UBound(Table)
        j = Len(Table(i).equiv)
        If (j = 4 Or j = 8) And IsNumeric(Left(Table(i).equiv, 1)) Then
            JIS = Chr("&h1B") & Chr("&h24") & Chr("&h42")
            JIS = JIS & Chr("&h" & Mid(Table(i).equiv, 1, 2))
            JIS = JIS & Chr("&h" & Mid(Table(i).equiv, 3, 2))
            If j = 8 Then
                JIS = JIS & Chr("&h" & Mid(Table(i).equiv, 5, 2))
                JIS = JIS & Chr("&h" & Mid(Table(i).equiv, 7, 2))
            End If
            JIS = JIS & Chr("&h1B") & Chr("&h28") & Chr("&h4A")
            Table(i).equiv = JIS
        End If
    Next
End Sub

Private Sub cmdKanji_Click()
    VScroll1.Value = 640
End Sub

Private Sub cmdNormal_Click()
    VScroll1.Value = 0
End Sub

Private Sub cmdSave_Click()
    WriteTable
End Sub

Private Sub Command1_Click()
    
End Sub

Private Sub Form_Load()
    Set tempMemDC = New CMemoryDC
    tempMemDC.Height = 16
    tempMemDC.Width = 14
    
    loadROM App.Path & "\Akazukin Cha Cha (J) Hacked.smc"
    
    ReDim Table(0)
    ReadTable
    
    Update
End Sub

Private Sub HScroll1_Scroll()
 StretchBlt Picture1.hdc, 0, 0, 128, 128, picTarget.hdc, (lastX \ 16) * 16, (lastY \ 16) * 16, 16 * HScroll1.Value, 16 * HScroll1.Value, SRCCOPY
 Picture1.Refresh
End Sub

Private Sub picTarget_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
 StretchBlt Picture1.hdc, 0, 0, 128, 128, picTarget.hdc, (X \ 16) * 16, (Y \ 16) * 16, 16 * 2, 16 * 2, SRCCOPY
 Picture1.Refresh
 lastX = X
 lastY = Y
End Sub

Private Sub picTarget_MouseMove(Button As Integer, Shift As Integer, X As Single, Y As Single)
 If Button = 1 Then
  StretchBlt Picture1.hdc, 0, 0, 128, 128, picTarget.hdc, (X \ 16) * 16, (Y \ 16) * 16, 16 * HScroll1.Value, 16 * HScroll1.Value, SRCCOPY
  Picture1.Refresh
  lastX = X
  lastY = Y
 End If
End Sub

Private Sub DrawTiles(Offset As Long)
 On Error Resume Next
 Dim myTile As SNESTile

 picTarget.Cls
 
  For w = 0 To 1
   
   For j = 0 To 7
    myTile.Bpp(0).Row(j) = ROMData(Offset + (j * 2) + (w * 14))
    myTile.Bpp(1).Row(j) = ROMData(Offset + (j * 2) + (w * 14) + 1)
   Next
  
   For j = 0 To 6
    For i = 0 To 7
     
     pp = (myTile.Bpp(0).Row(j) \ (2 ^ (7 - i))) And 1
     'tempMemDC.PixelColor(i, (w * 8) + j) = RGB(pp * 255, pp * 255, pp * 255)
     tempMemDC.PixelColor(i, (w * 16) + j * 2) = RGB(pp * 255, pp * 255, pp * 255)
     
     pp = (myTile.Bpp(1).Row(j) \ (2 ^ (7 - i))) And 1
     'tempMemDC.PixelColor(i + 8, (w * 8) + j) = RGB(pp * 255, pp * 255, pp * 255)
     tempMemDC.PixelColor(i, (w * 16) + j * 2 + 1) = RGB(pp * 255, pp * 255, pp * 255)
    
    Next
   Next
  
  Next
 
 StretchBlt Picture1.hdc, 0, 0, 128, 128, tempMemDC.hdc, 0, 0, 14, 16, SRCCOPY
 Picture1.Refresh
End Sub

Private Sub txtEquiv_KeyDown(KeyCode As Integer, Shift As Integer)
Dim i As Long
    Select Case KeyCode
    Case vbKeyReturn
        Commit
    Case vbKeyUp
        Commit
        i = VScroll1.Value
        i = i - 1
        If i >= 0 Then VScroll1.Value = i
    Case vbKeyDown
        Commit
        i = VScroll1.Value
        i = i + 1
        If i <= VScroll1.Max Then VScroll1.Value = i
    End Select
End Sub

Private Sub Commit()
Dim i As Long
Dim found As Boolean
    For i = 0 To UBound(Table)
        If Table(i).code = txtCode.Text Then
            If Trim(txtEquiv.Text) = "" Then
                RemoveEntry i
            Else
                Table(i).equiv = txtEquiv.Text
            End If
            found = True
            Exit For
        End If
    Next
            
    If Trim(txtEquiv.Text) = "" Then Exit Sub
            
    If Not found Then
        ReDim Preserve Table(UBound(Table) + 1)
        Table(UBound(Table)).code = txtCode.Text
        Table(UBound(Table)).equiv = txtEquiv.Text
    End If
End Sub

Private Sub VScroll1_Change()
  Update
End Sub

Private Sub VScroll1_Scroll()
  Update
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


Private Sub Update()
  v = VScroll1.Value
  'DrawTiles &H158000 + v * 28
  DrawTiles &H158000 + v * 14
  
  Me.Caption = v
  
  
  txtEquiv.Text = ""
  
  If v >= 640 Then
    txtCode.Text = Hex(CLng(&HFD80& + v - 640))
    
    For i = 0 To UBound(Table)
        If Table(i).code = txtCode.Text Then Exit For
    Next
    If i <= UBound(Table) Then txtEquiv.Text = Table(i).equiv
  Else
    txtCode.Text = FormatEx(Hex(v), "00")
    For i = 0 To UBound(Table)
        If Table(i).code = txtCode.Text Then Exit For
    Next
    If i <= UBound(Table) Then txtEquiv.Text = Table(i).equiv
  
  End If
End Sub

Function HextoDec(hexval As String) As Long
Dim placeval As Long
Dim decval As Long
For i = Len(hexval) To 1 Step -1
 Select Case Mid$(hexval, i, 1)
  Case "0" To "9"
   placeval = Asc(Mid$(hexval, i, 1)) - Asc("0")
  Case "A" To "F"
   placeval = Asc(Mid$(hexval, i, 1)) - Asc("A") + 10
  Case "a" To "f"
   placeval = Asc(Mid$(hexval, i, 1)) - Asc("a") + 10
 End Select
 decval = decval + placeval * 16 ^ (Len(hexval) - i)
Next
HextoDec = decval
End Function


 'Select Case Bpp
 'Case 4
 '
 ' For h = 0 To 15
 ' For w = 0 To 15
 '  For j = 0 To 7
 '   myTile.Bpp(0).Row(j) = ROMData(Offset + j + (w * 32) + (h * 512))
 '   myTile.Bpp(1).Row(j) = ROMData(Offset + j + 4 + (w * 32) + (h * 512))
 '   myTile.Bpp(2).Row(j) = ROMData(Offset + j + 8 + (w * 32) + (h * 512))
 '   myTile.Bpp(3).Row(j) = ROMData(Offset + j + 16 + (w * 32) + (h * 512))
 '  Next

 ' For j = 0 To 7
 '   For i = 0 To 7
 '    pp = (myTile.Bpp(0).Row(j) \ (2 ^ (7 - i))) And 1
 '    pp = (pp * 2) Or ((myTile.Bpp(1).Row(j) \ (2 ^ (7 - i))) And 1)
 '    pp = (pp * 2) Or ((myTile.Bpp(2).Row(j) \ (2 ^ (7 - i))) And 1)
 '    pp = (pp * 2) Or ((myTile.Bpp(3).Row(j) \ (2 ^ (7 - i))) And 1)
 '    tempMemDC.PixelColor((w * 8) + i, (h * 8) + j) = myPalette(pp)
 '   Next
 '  Next
 
 ' Next
 'Next

 'BitBlt picTarget.hdc, 0, 0, 136, 136, tempMemDC.hdc, 0, 0, SRCCOPY
 'picTarget.Refresh

                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  