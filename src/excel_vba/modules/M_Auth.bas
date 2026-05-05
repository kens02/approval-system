Attribute VB_Name = "M_Auth"
'==============================================================================
' モジュール: M_Auth
' 概要      : 3層パスワード認証（決裁/環境設定）とセッション管理
'             デバッグモード時は認証をショートサーキットする
' 参照      : access-control.md, debug-mode.md
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' 認証レベル列挙
'   AuthLevel_Decision : 決裁パスワードが必要な操作（承認/差戻/決裁）
'   AuthLevel_Admin    : 環境設定パスワードが必要な操作（マスタ編集/クローズ等）
'------------------------------------------------------------------------------
Public Enum AuthLevel
    AuthLevel_None = 0
    AuthLevel_Decision = 1
    AuthLevel_Admin = 2
End Enum

' --- セッション情報（メモリ上のみ保持） ---
Private m_decisionAuthorized As Boolean         ' 決裁レベル認証済み
Private m_adminAuthorized As Boolean            ' 環境設定レベル認証済み
Private m_authorizedAt As Date                  ' 最終認証時刻（タイムアウト判定用）
Private m_failCount As Long                     ' 連続失敗回数
Private m_lockUntil As Date                     ' ロック解除時刻
Private m_adminPwdSession As String             ' 認証成功した環境設定パスワード平文（シート保護解除に使用）

' --- 設定定数 ---
Private Const SESSION_TIMEOUT_MIN As Long = 30  ' セッション有効期限（分）
Private Const MAX_FAIL_BEFORE_LOCK As Long = 3  ' ロックする失敗回数
Private Const LOCK_DURATION_MIN As Long = 5     ' ロック継続時間（分）

'------------------------------------------------------------------------------
' 関数: RequireAuth
' 機能 : 指定レベルの認証を要求する。未認証なら入力ダイアログを表示
' 引数 : level - 必要な認証レベル
' 戻値 : 認証成功なら True
' 備考 : デバッグモード中は無条件 True（debug-mode.md §3.1）
'------------------------------------------------------------------------------
Public Function RequireAuth(ByVal level As AuthLevel) As Boolean
    ' --- デバッグモード中は認証をスキップ ---
    On Error Resume Next
    If M_Debug.IsDebugMode() Then
        m_decisionAuthorized = True
        m_adminAuthorized = True
        m_authorizedAt = Now
        RequireAuth = True
        Exit Function
    End If
    On Error GoTo 0

    ' --- ロック中は拒否 ---
    If m_lockUntil > 0 And Now < m_lockUntil Then
        MsgBox "認証ロック中です。あと " & _
               DateDiff("n", Now, m_lockUntil) & " 分待ってください。", vbExclamation
        Exit Function
    End If

    ' --- 既存セッションが有効ならそのまま許可 ---
    If IsAuthorized(level) Then
        RequireAuth = True
        Exit Function
    End If

    ' --- パスワード入力ダイアログ ---
    Dim caption As String                       ' プロンプトに表示するラベル
    caption = IIf(level = AuthLevel_Admin, "環境設定パスワード", "決裁パスワード")

    Dim plain As String                         ' ユーザー入力された平文
    plain = ShowPasswordPrompt(caption)
    If Len(plain) = 0 Then Exit Function        ' キャンセル

    ' --- ハッシュ照合 ---
    Dim salt As String                          ' ハッシュ用ソルト
    Dim expected As String                      ' 期待するハッシュ
    Dim actual As String                        ' 入力値のハッシュ

    salt = M_Settings.GetString("password.salt", "")
    If level = AuthLevel_Admin Then
        expected = M_Settings.GetString("password.admin", "")
    Else
        expected = M_Settings.GetString("password.decision", "")
    End If
    actual = M_Util.HashPassword(plain, salt)

    If StrComp(actual, expected, vbBinaryCompare) = 0 Then
        m_authorizedAt = Now
        m_failCount = 0
        m_decisionAuthorized = True
        If level = AuthLevel_Admin Then
            m_adminAuthorized = True
            m_adminPwdSession = plain          ' シート保護解除に使うため平文を保持
        End If
        RequireAuth = True
    Else
        m_failCount = m_failCount + 1
        MsgBox "パスワードが違います", vbExclamation
        If m_failCount >= MAX_FAIL_BEFORE_LOCK Then
            m_lockUntil = DateAdd("n", LOCK_DURATION_MIN, Now)
            MsgBox "認証ロック: " & LOCK_DURATION_MIN & " 分間操作できません。", vbCritical
        End If
    End If
End Function

'------------------------------------------------------------------------------
' 関数: IsAuthorized
' 機能 : 指定レベルが現在のセッションで認証済みか判定する
' 備考 : セッションが SESSION_TIMEOUT_MIN を超えていれば失効扱い
'------------------------------------------------------------------------------
Public Function IsAuthorized(ByVal level As AuthLevel) As Boolean
    If m_authorizedAt = 0 Then Exit Function
    If DateDiff("n", m_authorizedAt, Now) > SESSION_TIMEOUT_MIN Then
        ResetSession
        Exit Function
    End If
    Select Case level
        Case AuthLevel_Decision
            IsAuthorized = m_decisionAuthorized Or m_adminAuthorized
        Case AuthLevel_Admin
            IsAuthorized = m_adminAuthorized
    End Select
End Function

'------------------------------------------------------------------------------
' プロシージャ: ResetSession
' 機能       : 認証セッションをクリアする
'------------------------------------------------------------------------------
Public Sub ResetSession()
    m_decisionAuthorized = False
    m_adminAuthorized = False
    m_authorizedAt = 0
    m_adminPwdSession = ""
End Sub

'------------------------------------------------------------------------------
' 関数: GetAdminPwdSession
' 機能 : 認証成功した環境設定パスワードの平文を返す（シート再保護に使用）
'        未認証なら空文字
'------------------------------------------------------------------------------
Public Function GetAdminPwdSession() As String
    GetAdminPwdSession = m_adminPwdSession
End Function

'------------------------------------------------------------------------------
' 関数: VerifyAdminPasswordStrict
' 機能 : デバッグモード切替時など、ショートサーキットを通さず厳密に
'        環境設定パスワードを検証する（debug-mode.md §4 RequireAdminAuth_Strict）
' 引数 : plain - 入力された平文
' 戻値 : 一致すれば True
'------------------------------------------------------------------------------
Public Function VerifyAdminPasswordStrict(ByVal plain As String) As Boolean
    Dim salt As String
    Dim expected As String
    Dim actual As String
    salt = M_Settings.GetString("password.salt", "")
    expected = M_Settings.GetString("password.admin", "")
    actual = M_Util.HashPassword(plain, salt)
    VerifyAdminPasswordStrict = (StrComp(actual, expected, vbBinaryCompare) = 0)

    If VerifyAdminPasswordStrict Then
        m_adminPwdSession = plain
    End If
End Function

'------------------------------------------------------------------------------
' プロシージャ: SetInitialPasswords
' 機能       : 初期パスワード（決裁・環境設定）を設定する
'              salt が無ければ自動生成し、それぞれのハッシュを環境設定に保存
' 引数       : decisionPlain, adminPlain - 平文パスワード
' 備考       : 初回セットアップ時のみ呼び出されることを想定
'------------------------------------------------------------------------------
Public Sub SetInitialPasswords(ByVal decisionPlain As String, ByVal adminPlain As String)
    Dim salt As String
    salt = M_Settings.GetString("password.salt", "")
    If Len(salt) = 0 Then
        salt = M_Util.NewGuid() & M_Util.NewGuid()
        M_Settings.SetString "password.salt", salt
    End If
    M_Settings.SetString "password.decision", M_Util.HashPassword(decisionPlain, salt)
    M_Settings.SetString "password.admin", M_Util.HashPassword(adminPlain, salt)
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ChangeDecisionPassword
' 機能       : 決裁パスワードを変更する
' 引数       : oldPlain, newPlain
' 備考       : 旧パスワードの照合に成功した場合のみ更新
'------------------------------------------------------------------------------
Public Sub ChangeDecisionPassword(ByVal oldPlain As String, ByVal newPlain As String)
    Dim salt As String
    Dim expected As String
    salt = M_Settings.GetString("password.salt", "")
    expected = M_Settings.GetString("password.decision", "")
    If StrComp(M_Util.HashPassword(oldPlain, salt), expected, vbBinaryCompare) <> 0 Then
        Err.Raise vbObjectError + 9001, , "現在の決裁パスワードが違います"
    End If
    M_Settings.SetString "password.decision", M_Util.HashPassword(newPlain, salt)
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ChangeAdminPassword
' 機能       : 環境設定パスワードを変更する
'              シート保護パスワードもこの値に再設定する必要があるため、
'              呼び出し側で対象シートの再保護を実施すること
'------------------------------------------------------------------------------
Public Sub ChangeAdminPassword(ByVal oldPlain As String, ByVal newPlain As String)
    Dim salt As String
    Dim expected As String
    salt = M_Settings.GetString("password.salt", "")
    expected = M_Settings.GetString("password.admin", "")
    If StrComp(M_Util.HashPassword(oldPlain, salt), expected, vbBinaryCompare) <> 0 Then
        Err.Raise vbObjectError + 9002, , "現在の環境設定パスワードが違います"
    End If

    ' 旧パスワードでシート保護を解除し、新パスワードで再保護する
    Dim ws As Worksheet
    For Each ws In ThisWorkbook.Worksheets
        On Error Resume Next
        ws.Unprotect Password:=oldPlain
        On Error GoTo 0
    Next ws

    M_Settings.SetString "password.admin", M_Util.HashPassword(newPlain, salt)
    m_adminPwdSession = newPlain
    M_Sheet.EnsureProtections
End Sub

'------------------------------------------------------------------------------
' 関数: ShowPasswordPrompt
' 機能 : F_PasswordPrompt UserForm を表示してパスワードを取得する
' 戻値 : 入力された平文（キャンセルは空文字）
'------------------------------------------------------------------------------
Private Function ShowPasswordPrompt(ByVal caption As String) As String
    Dim f As Object                             ' F_PasswordPrompt インスタンス
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_PasswordPrompt")
    ShowPasswordPrompt = f.Prompt(caption)
    Unload f
    Exit Function
Fallback:
    ' UserForm が無い環境では InputBox にフォールバック
    ShowPasswordPrompt = InputBox(caption & " を入力してください", "認証")
End Function
