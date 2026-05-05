Attribute VB_Name = "M_Sheet"
'==============================================================================
' モジュール: M_Sheet
' 概要      : シート保護の解除・再保護のヘルパ
'             特権操作は「保護解除→処理→再保護」の流れで一貫させる
'==============================================================================
Option Explicit

' --- シート種別ごとに参照される保護パスワード種別 ---
Private Const PWD_KIND_COMMON As Long = 1       ' 共通保護パスワード
Private Const PWD_KIND_ADMIN As Long = 2        ' 環境設定パスワード

'------------------------------------------------------------------------------
' プロシージャ: EnsureProtections
' 機能       : 全シートに対して所定のシート保護を再適用する
' 備考       : デバッグモード中は何もしない（debug-mode.md 参照）
'------------------------------------------------------------------------------
Public Sub EnsureProtections()
    Dim ws As Worksheet                         ' 各シート
    Dim pwd As String                           ' 適用するパスワード

    If IsDebugMode_Safe() Then Exit Sub

    For Each ws In ThisWorkbook.Worksheets
        pwd = ResolveProtectionPwd(ws.Name)
        If Not ws.ProtectContents Then
            On Error Resume Next
            ws.Protect Password:=pwd, UserInterfaceOnly:=True, _
                       AllowFormattingCells:=False
            On Error GoTo 0
        End If
    Next ws
End Sub

'------------------------------------------------------------------------------
' プロシージャ: UnprotectFor
' 機能       : 指定シートの保護を一時解除する
' 引数       : ws       - 解除対象シート
'              oldState - 元の保護状態を返す（再保護時の判定用、ByRef）
'------------------------------------------------------------------------------
Public Sub UnprotectFor(ByVal ws As Worksheet, ByRef oldState As Boolean)
    If IsDebugMode_Safe() Then
        oldState = False
        Exit Sub
    End If

    Dim pwd As String                           ' 解除に使うパスワード
    oldState = ws.ProtectContents
    If Not oldState Then Exit Sub

    pwd = ResolveProtectionPwd(ws.Name)
    On Error Resume Next
    ws.Unprotect Password:=pwd
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ReprotectIf
' 機能       : 元が保護されていた場合のみ、シートを再保護する
' 引数       : ws       - 対象シート
'              oldState - 解除前の保護状態
'------------------------------------------------------------------------------
Public Sub ReprotectIf(ByVal ws As Worksheet, ByVal oldState As Boolean)
    If IsDebugMode_Safe() Then Exit Sub        ' デバッグ中は再保護しない
    If Not oldState Then Exit Sub

    Dim pwd As String
    pwd = ResolveProtectionPwd(ws.Name)
    On Error Resume Next
    ws.Protect Password:=pwd, UserInterfaceOnly:=True, AllowFormattingCells:=False
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' 関数: ResolveProtectionPwd
' 機能 : シート名に応じて使用すべき保護パスワードを返す
'------------------------------------------------------------------------------
Public Function ResolveProtectionPwd(ByVal sheetName As String) As String
    Select Case sheetName
        Case "決裁ルート", "決裁ルートステップ", "ユーザーマスタ", _
             "メールテンプレート", "休暇残管理", "環境設定"
            ResolveProtectionPwd = M_Settings.M_Settings_GetAdminProtectPwd()
        Case Else
            ResolveProtectionPwd = M_Util.COMMON_SHEET_PROTECTION_PWD
    End Select
End Function

'------------------------------------------------------------------------------
' プロシージャ: AppendRow
' 機能       : 指定シートに1行追記する（保護解除→書込→再保護）
' 引数       : ws         - 対象シート
'              rowValues  - 1行分の値を A列から順に格納した配列
' 戻値       : 追記された行番号
'------------------------------------------------------------------------------
Public Function AppendRow(ByVal ws As Worksheet, ByRef rowValues As Variant) As Long
    Dim oldState As Boolean                     ' 元の保護状態
    Dim newRow As Long                          ' 追記行番号
    Dim i As Long                               ' 列インデックス

    UnprotectFor ws, oldState
    On Error GoTo Cleanup

    newRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row + 1
    If newRow < 2 Then newRow = 2

    For i = LBound(rowValues) To UBound(rowValues)
        ws.Cells(newRow, i + 1).Value = rowValues(i)
    Next i
    AppendRow = newRow

Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    ReprotectIf ws, oldState
    If errSaved <> 0 Then Err.Raise errSaved, , errMsg
End Function

'------------------------------------------------------------------------------
' プロシージャ: UpdateCell
' 機能       : 指定セルを保護解除→更新→再保護で書き込む
'------------------------------------------------------------------------------
Public Sub UpdateCell(ByVal ws As Worksheet, ByVal rowIdx As Long, _
                     ByVal colIdx As Long, ByVal value As Variant)
    Dim oldState As Boolean
    UnprotectFor ws, oldState
    On Error GoTo Cleanup
    ws.Cells(rowIdx, colIdx).Value = value
Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    ReprotectIf ws, oldState
    If errSaved <> 0 Then Err.Raise errSaved, , errMsg
End Sub

'------------------------------------------------------------------------------
' 関数: FindRowByValue
' 機能 : 指定列の値で行を検索する（一致する最初の行番号、見つからなければ0）
'------------------------------------------------------------------------------
Public Function FindRowByValue(ByVal ws As Worksheet, ByVal colIdx As Long, _
                                ByVal target As String) As Long
    Dim lastRow As Long
    Dim r As Long
    lastRow = ws.Cells(ws.Rows.Count, colIdx).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, colIdx).Value), target, vbTextCompare) = 0 Then
            FindRowByValue = r
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: IsDebugMode_Safe
' 機能 : デバッグモード判定（M_Debug 未読込でも例外にならない）
'------------------------------------------------------------------------------
Private Function IsDebugMode_Safe() As Boolean
    On Error Resume Next
    IsDebugMode_Safe = M_Debug.IsDebugMode()
    On Error GoTo 0
End Function
