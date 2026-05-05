Attribute VB_Name = "M_Debug"
'==============================================================================
' モジュール: M_Debug
' 概要      : デバッグモードの ON/OFF 切替と関連処理
'             ・パスワード認証の自動 OK
'             ・全シート保護の解除（再保護しない）
'             ・隠しシートの表示
'             ・メール送信のダイアログ表示化
' 参照      : debug-mode.md
'==============================================================================
Option Explicit

Private Const KEY_DEBUG_ENABLED As String = "debug.enabled"  ' 環境設定キー
Private Const TITLE_SUFFIX As String = " [デバッグモード]"   ' ウィンドウタイトル付与文字列

'------------------------------------------------------------------------------
' 関数: IsDebugMode
' 機能 : 現在デバッグモードか判定する
' 戻値 : True / False
'------------------------------------------------------------------------------
Public Function IsDebugMode() As Boolean
    On Error Resume Next
    IsDebugMode = M_Settings.GetBool(KEY_DEBUG_ENABLED, False)
    On Error GoTo 0
End Function

'------------------------------------------------------------------------------
' プロシージャ: ToggleDebugMode
' 機能       : デバッグモードを反転する（環境設定者メニューから呼ばれる）
'              切替操作自体は必ず厳密認証を通す（ショートサーキット禁止）
'------------------------------------------------------------------------------
Public Sub ToggleDebugMode()
    If IsDebugMode() Then
        DisableDebugMode
    Else
        EnableDebugMode
    End If
End Sub

'------------------------------------------------------------------------------
' プロシージャ: EnableDebugMode
' 機能       : デバッグモードを有効化する
'              シート保護の解除・隠しシート表示・UI更新を行う
' 備考       : 環境設定パスワードによる厳密認証が必須
'------------------------------------------------------------------------------
Public Sub EnableDebugMode()
    If Not RequireAdminAuth_Strict() Then Exit Sub

    M_Settings.SetString KEY_DEBUG_ENABLED, "TRUE"
    UnprotectAllSheets
    ShowAllSheets
    ApplyDebugUI True
    M_Logger.AppendDebug "debug_mode_enabled"

    MsgBox "デバッグモードを有効化しました。" & vbCrLf & vbCrLf & _
           "・パスワード認証を全てスキップします" & vbCrLf & _
           "・シート保護を解除します（再保護しません）" & vbCrLf & _
           "・隠しシートをすべて表示します" & vbCrLf & _
           "・メール送信はダイアログ表示のみとなります" & vbCrLf & vbCrLf & _
           "配布前に必ず OFF にしてください。", vbInformation, "デバッグモード ON"
End Sub

'------------------------------------------------------------------------------
' プロシージャ: DisableDebugMode
' 機能       : デバッグモードを解除し、運用既定の保護状態に復元する
'------------------------------------------------------------------------------
Public Sub DisableDebugMode()
    If Not RequireAdminAuth_Strict() Then Exit Sub

    M_Settings.SetString KEY_DEBUG_ENABLED, "FALSE"
    HideOperationalSheets
    M_Sheet.EnsureProtections
    ApplyDebugUI False
    M_Logger.AppendDebug "debug_mode_disabled"

    MsgBox "デバッグモードを解除しました。", vbInformation, "デバッグモード OFF"
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ShowMailDialog
' 機能       : メール送信内容をダイアログで表示する（実送信なし）
' 引数       : toAddr, subject, body, isHtml
'------------------------------------------------------------------------------
Public Sub ShowMailDialog(ByVal toAddr As String, ByVal subject As String, _
                          ByVal body As String, ByVal isHtml As Boolean)
    Dim f As Object                             ' F_DebugMailPreview インスタンス
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_DebugMailPreview")
    f.SetData toAddr, subject, body, isHtml
    f.Show vbModal
    Unload f
    Exit Sub
Fallback:
    ' UserForm が無い環境では MsgBox で代替
    MsgBox "[DEBUG] 送信予定メール" & vbCrLf & _
           "宛先: " & toAddr & vbCrLf & _
           "件名: " & subject & vbCrLf & _
           String(40, "-") & vbCrLf & body, _
           vbInformation, "デバッグモード: メール送信プレビュー"
End Sub

'------------------------------------------------------------------------------
' 関数: RequireAdminAuth_Strict
' 機能 : デバッグモード切替に使う厳密認証
'        M_Auth.RequireAuth はデバッグモード中ショートサーキットするため、
'        この関数では必ずパスワード入力＋ハッシュ照合を行う
'------------------------------------------------------------------------------
Private Function RequireAdminAuth_Strict() As Boolean
    Dim plain As String                         ' 入力された平文
    plain = InputBox("環境設定パスワード（デバッグモード切替）を入力してください", _
                     "デバッグモード切替認証")
    If Len(plain) = 0 Then Exit Function

    If M_Auth.VerifyAdminPasswordStrict(plain) Then
        RequireAdminAuth_Strict = True
    Else
        MsgBox "パスワードが違います", vbExclamation
    End If
End Function

'------------------------------------------------------------------------------
' プロシージャ: UnprotectAllSheets
' 機能       : 全シートの保護を可能な限り解除する
'              共通保護PWと環境設定パスワード両方を試す
'------------------------------------------------------------------------------
Private Sub UnprotectAllSheets()
    Dim ws As Worksheet
    Dim adminPwd As String
    adminPwd = M_Auth.GetAdminPwdSession()
    For Each ws In ThisWorkbook.Worksheets
        On Error Resume Next
        ws.Unprotect Password:=M_Util.COMMON_SHEET_PROTECTION_PWD
        ws.Unprotect Password:=adminPwd
        ws.Unprotect                            ' 念のためパスワード無しでも試す
        On Error GoTo 0
    Next ws
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ShowAllSheets
' 機能       : すべてのシートを表示状態にする（非常に隠す→表示）
'------------------------------------------------------------------------------
Private Sub ShowAllSheets()
    Dim ws As Worksheet
    For Each ws In ThisWorkbook.Worksheets
        On Error Resume Next
        ws.Visible = xlSheetVisible
        On Error GoTo 0
    Next ws
End Sub

'------------------------------------------------------------------------------
' プロシージャ: HideOperationalSheets
' 機能       : 運用時に隠すべきシート（環境設定など）を再度「非常に隠す」
'------------------------------------------------------------------------------
Private Sub HideOperationalSheets()
    On Error Resume Next
    ' 表示シートが他に存在することを保証してから非表示化
    Dim ws As Worksheet
    Set ws = ThisWorkbook.Worksheets("環境設定")
    If Not ws Is Nothing Then
        If ThisWorkbook.Worksheets.Count > 1 Then
            ws.Visible = xlSheetVeryHidden
        End If
    End If
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ApplyDebugUI
' 機能       : ウィンドウタイトル・ステータスバーへ視覚的フィードバックを反映
' 引数       : enabled - True: ON 表示 / False: 通常表示
'------------------------------------------------------------------------------
Private Sub ApplyDebugUI(ByVal enabled As Boolean)
    Dim w As Window
    On Error Resume Next
    Set w = ThisWorkbook.Windows(1)
    If w Is Nothing Then Exit Sub

    If enabled Then
        If InStr(w.caption, TITLE_SUFFIX) = 0 Then
            w.caption = w.caption & TITLE_SUFFIX
        End If
        Application.StatusBar = "⚠ デバッグモード中（パスワード認証/メール送信が無効です）"
    Else
        w.caption = Replace(w.caption, TITLE_SUFFIX, "")
        Application.StatusBar = False
    End If
    On Error GoTo 0
End Sub
