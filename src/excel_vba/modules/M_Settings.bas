Attribute VB_Name = "M_Settings"
'==============================================================================
' モジュール: M_Settings
' 概要      : 環境設定シート（キー=値方式）へのアクセス層
'             起動時にメモリへキャッシュし、Set 時はシート保護を解除して書き戻す
'==============================================================================
Option Explicit

' --- シート名・列番号定数 ---
Public Const SHEET_SETTINGS As String = "環境設定"
Private Const COL_KEY As Long = 1               ' setting_key 列
Private Const COL_VALUE As Long = 2             ' setting_value 列
Private Const COL_DESCRIPTION As Long = 3       ' description 列
Private Const COL_IS_SECRET As Long = 4         ' is_secret 列

' --- メモリキャッシュ（Dictionary） ---
Private m_cache As Object                       ' Scripting.Dictionary（キー=値）
Private m_cacheLoaded As Boolean                ' キャッシュ読込済みフラグ

'------------------------------------------------------------------------------
' プロシージャ: LoadCache
' 機能       : 環境設定シートを読み込み、Dictionary キャッシュを構築する
' 備考       : Workbook_Open または初回アクセス時に呼ばれる
'------------------------------------------------------------------------------
Public Sub LoadCache()
    Dim ws As Worksheet                         ' 環境設定シート
    Dim lastRow As Long                         ' データ最終行
    Dim r As Long                               ' ループインデックス
    Dim k As String                             ' 設定キー
    Dim v As String                             ' 設定値

    Set m_cache = CreateObject("Scripting.Dictionary")
    m_cache.CompareMode = 1 ' vbTextCompare（大文字小文字を区別しない）

    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets(SHEET_SETTINGS)
    On Error GoTo 0
    If ws Is Nothing Then
        m_cacheLoaded = True
        Exit Sub
    End If

    ' 「非常に隠す」状態でも値の読み取りは可能
    lastRow = ws.Cells(ws.Rows.Count, COL_KEY).End(xlUp).Row
    For r = 2 To lastRow
        k = M_Util.SafeCStr(ws.Cells(r, COL_KEY).Value)
        If Len(k) > 0 Then
            v = M_Util.SafeCStr(ws.Cells(r, COL_VALUE).Value)
            m_cache(k) = v
        End If
    Next r
    m_cacheLoaded = True
End Sub

'------------------------------------------------------------------------------
' 関数: GetString
' 機能 : 設定値を文字列で取得する
' 引数 : key          - 設定キー
'        defaultValue - キーが無い場合の既定値（任意）
'------------------------------------------------------------------------------
Public Function GetString(ByVal key As String, Optional ByVal defaultValue As String = "") As String
    If Not m_cacheLoaded Then LoadCache
    If m_cache.Exists(key) Then
        GetString = CStr(m_cache(key))
    Else
        GetString = defaultValue
    End If
End Function

'------------------------------------------------------------------------------
' 関数: GetLong
' 機能 : 設定値を Long で取得する（数値変換できない場合は既定値を返す）
'------------------------------------------------------------------------------
Public Function GetLong(ByVal key As String, Optional ByVal defaultValue As Long = 0) As Long
    Dim s As String                             ' 取得した文字列値
    s = GetString(key, "")
    If Len(s) = 0 Or Not IsNumeric(s) Then
        GetLong = defaultValue
    Else
        GetLong = CLng(s)
    End If
End Function

'------------------------------------------------------------------------------
' 関数: GetDouble
' 機能 : 設定値を Double で取得する
'------------------------------------------------------------------------------
Public Function GetDouble(ByVal key As String, Optional ByVal defaultValue As Double = 0#) As Double
    Dim s As String
    s = GetString(key, "")
    If Len(s) = 0 Or Not IsNumeric(s) Then
        GetDouble = defaultValue
    Else
        GetDouble = CDbl(s)
    End If
End Function

'------------------------------------------------------------------------------
' 関数: GetBool
' 機能 : 設定値を Boolean で取得する
'------------------------------------------------------------------------------
Public Function GetBool(ByVal key As String, Optional ByVal defaultValue As Boolean = False) As Boolean
    Dim s As String
    s = GetString(key, "")
    If Len(s) = 0 Then
        GetBool = defaultValue
    Else
        GetBool = M_Util.StrToBool(s)
    End If
End Function

'------------------------------------------------------------------------------
' プロシージャ: SetString
' 機能       : 設定値を保存する（キャッシュ更新＋シート書き込み）
' 引数       : key, value
' 備考       : シート保護が掛かっている場合は一時解除→書込→再保護
'------------------------------------------------------------------------------
Public Sub SetString(ByVal key As String, ByVal value As String)
    If Not m_cacheLoaded Then LoadCache
    m_cache(key) = value
    PersistOne key, value
End Sub

'------------------------------------------------------------------------------
' プロシージャ: PersistOne
' 機能       : 1キーの値を環境設定シートへ書き戻す（保護解除→書込→再保護）
' 引数       : key, value
' 備考       : 既存キーが無ければ末尾に追加。デバッグモード中は再保護しない
'------------------------------------------------------------------------------
Private Sub PersistOne(ByVal key As String, ByVal value As String)
    Dim ws As Worksheet                         ' 環境設定シート
    Dim wasProtected As Boolean                 ' 元の保護状態
    Dim row As Long                             ' 書き込み行
    Dim adminPwd As String                      ' 環境設定パスワード

    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets(SHEET_SETTINGS)
    On Error GoTo 0
    If ws Is Nothing Then Exit Sub

    ' 環境設定シートの保護パスワードは環境設定パスワードを使う設計
    adminPwd = M_Settings_GetAdminProtectPwd()

    wasProtected = ws.ProtectContents
    On Error Resume Next
    If wasProtected Then ws.Unprotect Password:=adminPwd
    On Error GoTo 0

    row = FindRowByKey(ws, key)
    If row = 0 Then
        ' 末尾に追加
        row = ws.Cells(ws.Rows.Count, COL_KEY).End(xlUp).Row + 1
        If row < 2 Then row = 2
        ws.Cells(row, COL_KEY).Value = key
    End If
    ws.Cells(row, COL_VALUE).Value = value

    ' デバッグモード中は再保護しない（debug-mode.md 参照）
    If wasProtected And Not IsDebugMode_Safe() Then
        ws.Protect Password:=adminPwd, UserInterfaceOnly:=True, _
                   AllowFormattingCells:=False
    End If
End Sub

'------------------------------------------------------------------------------
' 関数: FindRowByKey
' 機能 : 設定キーの行番号を返す（無ければ 0）
'------------------------------------------------------------------------------
Private Function FindRowByKey(ByVal ws As Worksheet, ByVal key As String) As Long
    Dim lastRow As Long                         ' 最終行
    Dim r As Long
    lastRow = ws.Cells(ws.Rows.Count, COL_KEY).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, COL_KEY).Value), key, vbTextCompare) = 0 Then
            FindRowByKey = r
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: M_Settings_GetAdminProtectPwd
' 機能 : 環境設定シート保護に使うパスワードを取得する
' 備考 : 認証セッション保持のパスワード平文があればそれを使い、
'        無ければ共通保護パスワードへフォールバックする
'------------------------------------------------------------------------------
Public Function M_Settings_GetAdminProtectPwd() As String
    Dim p As String
    p = M_Auth.GetAdminPwdSession()
    If Len(p) > 0 Then
        M_Settings_GetAdminProtectPwd = p
    Else
        M_Settings_GetAdminProtectPwd = M_Util.COMMON_SHEET_PROTECTION_PWD
    End If
End Function

'------------------------------------------------------------------------------
' 関数: IsDebugMode_Safe
' 機能 : M_Debug 未読込でも例外にならないデバッグ判定（循環参照回避）
'------------------------------------------------------------------------------
Private Function IsDebugMode_Safe() As Boolean
    On Error Resume Next
    IsDebugMode_Safe = M_Debug.IsDebugMode()
    On Error GoTo 0
End Function

'------------------------------------------------------------------------------
' 関数: GetAdminEmails
' 機能 : 環境設定者ロールを持つユーザーのメールアドレス一覧を返す
' 戻値 : Variant 配列
'------------------------------------------------------------------------------
Public Function GetAdminEmails() As Variant
    Dim ws As Worksheet                         ' ユーザーマスタシート
    Dim lastRow As Long
    Dim r As Long
    Dim col As Collection
    Dim arr() As String
    Dim i As Long

    Set col = New Collection
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then
        GetAdminEmails = Array()
        Exit Function
    End If

    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        ' is_active(J列) = TRUE かつ role_admin(I列) = TRUE のみ
        If M_Util.StrToBool(ws.Cells(r, 10).Value) And M_Util.StrToBool(ws.Cells(r, 9).Value) Then
            col.Add M_Util.SafeCStr(ws.Cells(r, 5).Value)
        End If
    Next r

    If col.Count = 0 Then
        GetAdminEmails = Array()
        Exit Function
    End If

    ReDim arr(0 To col.Count - 1)
    For i = 1 To col.Count
        arr(i - 1) = col(i)
    Next i
    GetAdminEmails = arr
End Function

'------------------------------------------------------------------------------
' 関数: LookupUserIdByLogin
' 機能 : Windows ログオン名から user_id を解決する（暫定実装：display_name 一致）
' 引数 : winUser - Windows ログオン名
' 戻値 : 該当 user_id（見つからない場合は空文字）
' 備考 : ユーザーマスタの A列 user_id, D列 display_name を参照
'        将来は environ.user_id_map.{winUser} を環境設定に持たせる拡張を想定
'------------------------------------------------------------------------------
Public Function LookupUserIdByLogin(ByVal winUser As String) As String
    Dim ws As Worksheet                         ' ユーザーマスタ
    Dim lastRow As Long
    Dim r As Long
    Dim mappedKey As String                     ' 環境設定の手動マップ用キー

    ' 1) 環境設定の手動マップを優先
    mappedKey = "user_map." & winUser
    LookupUserIdByLogin = GetString(mappedKey, "")
    If Len(LookupUserIdByLogin) > 0 Then Exit Function

    ' 2) ユーザーマスタの display_name と一致するものを返す
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 4).Value), winUser, vbTextCompare) = 0 Then
            LookupUserIdByLogin = M_Util.SafeCStr(ws.Cells(r, 1).Value)
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: GetTemplate
' 機能 : メールテンプレートを取得する（Dictionary 形式 {subject, body, is_html}）
' 引数 : eventType - submitted / step_approved / rejected / decided / closed / cancelled
'------------------------------------------------------------------------------
Public Function GetTemplate(ByVal eventType As String) As Object
    Dim ws As Worksheet                         ' メールテンプレートシート
    Dim lastRow As Long
    Dim r As Long
    Dim dict As Object                          ' 戻り値の辞書

    Set dict = CreateObject("Scripting.Dictionary")
    dict("subject") = "[" & eventType & "] {申請番号}"
    dict("body") = "{申請者氏名} さんの申請です。" & vbCrLf & "ファイル: {ファイルパス}"
    dict("is_html") = False

    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("メールテンプレート")
    On Error GoTo 0
    If ws Is Nothing Then
        Set GetTemplate = dict
        Exit Function
    End If

    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 2).Value), eventType, vbTextCompare) = 0 Then
            dict("subject") = M_Util.SafeCStr(ws.Cells(r, 3).Value)
            dict("body") = M_Util.SafeCStr(ws.Cells(r, 4).Value)
            dict("is_html") = M_Util.StrToBool(ws.Cells(r, 5).Value)
            Exit For
        End If
    Next r
    Set GetTemplate = dict
End Function
