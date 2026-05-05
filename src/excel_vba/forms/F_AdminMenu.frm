VERSION 5.00
Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F_AdminMenu
   Caption         =   "環境設定メニュー"
   ClientHeight    =   6600
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   5400
   OleObjectBlob   =   "F_AdminMenu.frx":0000
   StartUpPosition =   1  'オーナー フォームの中央
End
Attribute VB_Name = "F_AdminMenu"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
'==============================================================================
' UserForm: F_AdminMenu
' 概要    : 環境設定者向けメニュー画面
'           各種マスタ編集・バッチ実行・パスワード変更・デバッグモード切替
' 備考    : 必要なコントロール（CommandButton）
'           btnUsers, btnRoutes, btnTemplates, btnBalances,
'           btnGrantBatch, btnCarryOverBatch,
'           btnChangeDecisionPwd, btnChangeAdminPwd,
'           btnExportCsv, btnVerifyLog, btnForceUnlock,
'           btnToggleDebug, lblDebugStatus,
'           btnClose
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' イベント: UserForm_Initialize
' 機能    : フォーム初期化時。デバッグモード状態を表示
'------------------------------------------------------------------------------
Private Sub UserForm_Initialize()
    On Error Resume Next
    Me.lblDebugStatus.caption = "現在: " & IIf(M_Debug.IsDebugMode(), "デバッグモード", "通常モード")
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' イベント: btnUsers_Click
' 機能    : ユーザーマスタシートを編集状態にして表示
'------------------------------------------------------------------------------
Private Sub btnUsers_Click()
    OpenSheetUnprotected "ユーザーマスタ"
End Sub

'------------------------------------------------------------------------------
' イベント: btnRoutes_Click
' 機能    : 決裁ルート関連シートを表示
'------------------------------------------------------------------------------
Private Sub btnRoutes_Click()
    OpenSheetUnprotected "決裁ルート"
End Sub

'------------------------------------------------------------------------------
' イベント: btnTemplates_Click
' 機能    : メールテンプレートシートを表示
'------------------------------------------------------------------------------
Private Sub btnTemplates_Click()
    OpenSheetUnprotected "メールテンプレート"
End Sub

'------------------------------------------------------------------------------
' イベント: btnBalances_Click
' 機能    : 休暇残管理シートを表示
'------------------------------------------------------------------------------
Private Sub btnBalances_Click()
    OpenSheetUnprotected "休暇残管理"
End Sub

'------------------------------------------------------------------------------
' イベント: btnGrantBatch_Click
' 機能    : 月次付与バッチを実行する
'------------------------------------------------------------------------------
Private Sub btnGrantBatch_Click()
    M_LeaveBalance.RunMonthlyGrantBatch
End Sub

'------------------------------------------------------------------------------
' イベント: btnCarryOverBatch_Click
' 機能    : 年度繰越バッチを実行する
'------------------------------------------------------------------------------
Private Sub btnCarryOverBatch_Click()
    M_LeaveBalance.RunFiscalYearCarryOverBatch
End Sub

'------------------------------------------------------------------------------
' イベント: btnChangeDecisionPwd_Click
' 機能    : 決裁パスワードを変更する
'------------------------------------------------------------------------------
Private Sub btnChangeDecisionPwd_Click()
    Dim oldPwd As String, newPwd1 As String, newPwd2 As String
    oldPwd = InputBox("現在の決裁パスワードを入力してください", "決裁パスワード変更")
    If Len(oldPwd) = 0 Then Exit Sub
    newPwd1 = InputBox("新しい決裁パスワードを入力してください", "決裁パスワード変更")
    If Len(newPwd1) = 0 Then Exit Sub
    newPwd2 = InputBox("もう一度新しい決裁パスワードを入力してください", "決裁パスワード変更")
    If newPwd1 <> newPwd2 Then
        MsgBox "新しいパスワードが一致しません", vbExclamation
        Exit Sub
    End If
    On Error GoTo Failed
    M_Auth.ChangeDecisionPassword oldPwd, newPwd1
    MsgBox "決裁パスワードを変更しました", vbInformation
    Exit Sub
Failed:
    MsgBox "変更失敗: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' イベント: btnChangeAdminPwd_Click
' 機能    : 環境設定パスワードを変更する
'------------------------------------------------------------------------------
Private Sub btnChangeAdminPwd_Click()
    Dim oldPwd As String, newPwd1 As String, newPwd2 As String
    oldPwd = InputBox("現在の環境設定パスワードを入力してください", "環境設定パスワード変更")
    If Len(oldPwd) = 0 Then Exit Sub
    newPwd1 = InputBox("新しい環境設定パスワードを入力してください", "環境設定パスワード変更")
    If Len(newPwd1) = 0 Then Exit Sub
    newPwd2 = InputBox("もう一度新しい環境設定パスワードを入力してください", "環境設定パスワード変更")
    If newPwd1 <> newPwd2 Then
        MsgBox "新しいパスワードが一致しません", vbExclamation
        Exit Sub
    End If
    On Error GoTo Failed
    M_Auth.ChangeAdminPassword oldPwd, newPwd1
    MsgBox "環境設定パスワードを変更しました", vbInformation
    Exit Sub
Failed:
    MsgBox "変更失敗: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' イベント: btnExportCsv_Click
' 機能    : CSV エクスポートを実行する
'------------------------------------------------------------------------------
Private Sub btnExportCsv_Click()
    M_Main.ExportCsv
End Sub

'------------------------------------------------------------------------------
' イベント: btnVerifyLog_Click
' 機能    : 操作ログのハッシュチェーン整合性を検証する
'------------------------------------------------------------------------------
Private Sub btnVerifyLog_Click()
    If M_Logger.VerifyLogChain() Then
        MsgBox "操作ログの整合性は問題ありません", vbInformation
    Else
        MsgBox "操作ログに改ざんの疑いがあります", vbExclamation
    End If
End Sub

'------------------------------------------------------------------------------
' イベント: btnForceUnlock_Click
' 機能    : 残存ロックファイルを強制削除する
'------------------------------------------------------------------------------
Private Sub btnForceUnlock_Click()
    M_Lock.ForceReleaseLock
End Sub

'------------------------------------------------------------------------------
' イベント: btnToggleDebug_Click
' 機能    : デバッグモードを切り替える
'------------------------------------------------------------------------------
Private Sub btnToggleDebug_Click()
    M_Debug.ToggleDebugMode
    On Error Resume Next
    Me.lblDebugStatus.caption = "現在: " & IIf(M_Debug.IsDebugMode(), "デバッグモード", "通常モード")
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' イベント: btnClose_Click
' 機能    : メニューを閉じる
'------------------------------------------------------------------------------
Private Sub btnClose_Click()
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' プロシージャ: OpenSheetUnprotected
' 機能       : 指定シートを保護解除（環境設定者として）して表示する
'------------------------------------------------------------------------------
Private Sub OpenSheetUnprotected(ByVal sheetName As String)
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets(sheetName)
    On Error GoTo 0
    If ws Is Nothing Then
        MsgBox sheetName & " シートが見つかりません", vbExclamation
        Exit Sub
    End If

    Dim oldState As Boolean                     ' 元の保護状態
    M_Sheet.UnprotectFor ws, oldState
    ws.Visible = xlSheetVisible
    ws.Activate
    ' 編集後はメニュー側で再保護を任せる（フォーム終了時 or 環境設定パスワードが必要）
End Sub
