VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "ThisWorkbook"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = True
'==============================================================================
' クラス: ThisWorkbook（イベントハンドラ）
' 概要  : Workbook_Open / Workbook_BeforeClose
'         起動時のロック制御・キャッシュ初期化・保護再適用、
'         終了時のロック解放を担当する
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: Workbook_Open
' 機能       : Bookを開いた直後に実行される
'              1) ロックファイルチェック（他者編集中なら読取専用）
'              2) 環境設定キャッシュ読込
'              3) シート保護の再適用
'              4) 操作ログのハッシュチェーン整合性検証
'              5) ダッシュボードシートをアクティブ化
'------------------------------------------------------------------------------
Private Sub Workbook_Open()
    On Error GoTo Failed

    ' 1) ロック取得
    If Not M_Lock.AcquireLock() Then
        ThisWorkbook.ChangeFileAccess Mode:=xlReadOnly
        MsgBox "他のユーザーが編集中のため読み取り専用で開きました。" & vbCrLf & _
               "ロック保有者: " & M_Lock.GetLockHolder(), vbInformation
    End If

    ' 2) 環境設定キャッシュを構築
    M_Settings.LoadCache

    ' 3) デバッグモードで終了されていれば UI に反映
    If M_Debug.IsDebugMode() Then
        Application.StatusBar = "⚠ デバッグモード中（パスワード認証/メール送信が無効です）"
    End If

    ' 4) シート保護の再適用（デバッグモードなら何もしない）
    M_Sheet.EnsureProtections

    ' 5) ハッシュチェーン整合性検証（任意）
    If M_Settings.GetBool("audit.verify_on_open", False) Then
        If Not M_Logger.VerifyLogChain() Then
            MsgBox "操作ログに改ざんの疑いがあります。環境設定者に連絡してください。", _
                   vbExclamation
        End If
    End If

    ' 6) ダッシュボード優先表示（無ければスキップ）
    On Error Resume Next
    ThisWorkbook.Worksheets("ダッシュボード").Activate
    On Error GoTo 0
    Exit Sub

Failed:
    MsgBox "起動処理でエラー: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Workbook_BeforeClose
' 機能       : Book を閉じる直前にロックを解放する
'              デバッグモードのまま閉じる場合は警告を表示する
'------------------------------------------------------------------------------
Private Sub Workbook_BeforeClose(Cancel As Boolean)
    On Error Resume Next
    If M_Debug.IsDebugMode() Then
        MsgBox "デバッグモードのまま閉じます。次回起動時もデバッグモードで開きます。" & vbCrLf & _
               "配布前に必ず OFF にしてください。", vbInformation
    End If
    M_Lock.ReleaseLock
    On Error GoTo 0
End Sub
