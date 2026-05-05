Attribute VB_Name = "M_Lock"
'==============================================================================
' モジュール: M_Lock
' 概要      : ロックファイル方式による同時編集の抑止
'             共有フォルダ上に .lock ファイルを生成し、二人目以降は読み取り専用
'==============================================================================
Option Explicit

Private Const LOCK_FILE_NAME As String = ".lock"

'------------------------------------------------------------------------------
' 関数: AcquireLock
' 機能 : ロックファイルを生成して排他取得する
' 戻値 : 取得成功なら True、既に他者が編集中なら False
'------------------------------------------------------------------------------
Public Function AcquireLock() As Boolean
    Dim path As String                          ' ロックファイルのフルパス
    Dim fnum As Integer                         ' ファイル番号

    If Not M_Settings.GetBool("lock.enabled", True) Then
        AcquireLock = True
        Exit Function
    End If

    path = LockFilePath()
    If Len(Dir(path)) > 0 Then
        AcquireLock = False
        Exit Function
    End If

    On Error Resume Next
    fnum = FreeFile
    Open path For Output As #fnum
    If Err.Number <> 0 Then
        ' 共有フォルダのアクセス権が無い等の理由で書込失敗 → ロックなしで継続
        On Error GoTo 0
        AcquireLock = True
        Exit Function
    End If
    Print #fnum, M_Util.GetWindowsUserName() & ":" & M_Util.NowString()
    Close #fnum
    On Error GoTo 0
    AcquireLock = True
End Function

'------------------------------------------------------------------------------
' プロシージャ: ReleaseLock
' 機能       : ロックファイルを削除する（Workbook_BeforeClose から呼ばれる）
'------------------------------------------------------------------------------
Public Sub ReleaseLock()
    On Error Resume Next
    Kill LockFilePath()
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ForceReleaseLock
' 機能       : 環境設定者がロックを強制解除する（異常終了で残った場合の救済）
'------------------------------------------------------------------------------
Public Sub ForceReleaseLock()
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub
    ReleaseLock
    MsgBox "ロックを強制解除しました。", vbInformation
End Sub

'------------------------------------------------------------------------------
' 関数: LockFilePath
' 機能 : ロックファイルのフルパスを返す
'------------------------------------------------------------------------------
Private Function LockFilePath() As String
    LockFilePath = ThisWorkbook.path & Application.PathSeparator & LOCK_FILE_NAME
End Function

'------------------------------------------------------------------------------
' 関数: GetLockHolder
' 機能 : 現在のロック保有者文字列を返す（"username:timestamp"）
' 戻値 : ロックが無ければ空文字列
'------------------------------------------------------------------------------
Public Function GetLockHolder() As String
    Dim path As String
    Dim fnum As Integer
    Dim line As String

    path = LockFilePath()
    If Len(Dir(path)) = 0 Then Exit Function

    On Error Resume Next
    fnum = FreeFile
    Open path For Input As #fnum
    If Err.Number = 0 Then
        Line Input #fnum, line
        Close #fnum
    End If
    On Error GoTo 0
    GetLockHolder = line
End Function
