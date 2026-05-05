Attribute VB_Name = "M_Print"
'==============================================================================
' モジュール: M_Print
' 概要      : 印刷機能（定型用紙 A4縦 / 一覧表 A4横）
' 参照      : screen-design.md §6, basic-design.md §10
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: PrintForm
' 機能       : 指定申請を定型用紙に流し込んで印刷する
' 引数       : applicationId
' 備考       : 定型用紙シートをアクティブ化し、入力欄にデータを差し込み、
'              window.print の代わりに ActiveSheet.PrintOut を実行
'------------------------------------------------------------------------------
Public Sub PrintForm(ByVal applicationId As String)
    Dim app As C_Application                    ' 印刷対象申請
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then
        MsgBox "申請が見つかりません", vbExclamation
        Exit Sub
    End If

    Dim ws As Worksheet                         ' 定型用紙シート
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("定型用紙")
    On Error GoTo 0
    If ws Is Nothing Then
        MsgBox "定型用紙シートが見つかりません", vbExclamation
        Exit Sub
    End If

    Dim oldState As Boolean                     ' 元の保護状態
    M_Sheet.UnprotectFor ws, oldState
    On Error GoTo Cleanup

    ' 入力欄への差し込み（セル位置は screen-design.md §2.1 に準拠）
    ws.Range("C3").Value = app.ApplicationNumber
    ws.Range("F3").Value = M_Util.ToIso(app.SubmittedAt)
    ws.Range("C4").Value = M_Application.GetApplicantName(app)
    ws.Range("C6").Value = "年次有給休暇"
    ws.Range("C7").Value = IIf(app.TakeUnit = "hour", "時間取得", "日取得")
    ws.Range("C8").Value = app.LeaveDateFrom
    ws.Range("F8").Value = app.LeaveDateTo
    ws.Range("C9").Value = app.LeaveTimeFrom
    ws.Range("F9").Value = app.LeaveTimeTo
    ws.Range("C12").Value = app.Reason
    ws.Range("C13").Value = app.Remarks

    ' ページ設定
    With ws.PageSetup
        .Orientation = xlPortrait
        .PaperSize = xlPaperA4
        .CenterHorizontally = True
    End With
    ws.PrintOut

Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    M_Sheet.ReprotectIf ws, oldState
    If errSaved <> 0 Then Err.Raise errSaved, , errMsg
End Sub

'------------------------------------------------------------------------------
' プロシージャ: PrintList
' 機能       : 申請リストの可視範囲を A4横で印刷する
'------------------------------------------------------------------------------
Public Sub PrintList()
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("申請リスト")
    On Error GoTo 0
    If ws Is Nothing Then
        MsgBox "申請リストが見つかりません", vbExclamation
        Exit Sub
    End If

    With ws.PageSetup
        .Orientation = xlLandscape
        .PaperSize = xlPaperA4
        .PrintTitleRows = "$1:$1"
        .CenterHorizontally = True
        .Zoom = False
        .FitToPagesWide = 1
        .FitToPagesTall = False
    End With
    ws.PrintOut
End Sub
