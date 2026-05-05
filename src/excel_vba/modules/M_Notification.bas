Attribute VB_Name = "M_Notification"
'==============================================================================
' モジュール: M_Notification
' 概要      : メール通知（Outlook COM 自動化 / CDO）と
'             テンプレートのプレースホルダ展開
' 参照      : basic-design.md §7, debug-mode.md §3.4
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: Send
' 機能       : 指定イベントのメールを宛先配列に対して送信する
' 引数       : eventType   - submitted/step_approved/rejected/decided/closed/cancelled
'              app         - 申請オブジェクト
'              recipients  - 宛先メールアドレス配列
'              comment     - 差し戻し等のコメント（任意）
'------------------------------------------------------------------------------
Public Sub Send(ByVal eventType As String, ByVal app As C_Application, _
                ByRef recipients As Variant, ByVal comment As String)
    SendInternal eventType, app, recipients, comment, ""
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendWithNewApp
' 機能       : 差し戻し時のように、新申請IDを通知本文に含めて送信する
'------------------------------------------------------------------------------
Public Sub SendWithNewApp(ByVal eventType As String, ByVal app As C_Application, _
                          ByRef recipients As Variant, ByVal comment As String, _
                          ByVal newAppId As String)
    SendInternal eventType, app, recipients, comment, newAppId
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendMany
' 機能       : Collection の宛先一覧に対して送信する
'------------------------------------------------------------------------------
Public Sub SendMany(ByVal eventType As String, ByVal app As C_Application, _
                    ByVal recipients As Collection, ByVal comment As String)
    If recipients Is Nothing Then Exit Sub
    If recipients.Count = 0 Then Exit Sub

    Dim arr() As String
    Dim i As Long
    ReDim arr(0 To recipients.Count - 1)
    For i = 1 To recipients.Count
        arr(i - 1) = CStr(recipients(i))
    Next i
    Send eventType, app, arr, comment
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendInternal
' 機能       : 送信処理の本体
'              テンプレート取得 → プレースホルダ展開 → 宛先ごとに送信＆ログ
'------------------------------------------------------------------------------
Private Sub SendInternal(ByVal eventType As String, ByVal app As C_Application, _
                          ByRef recipients As Variant, ByVal comment As String, _
                          ByVal newAppId As String)
    Dim tmpl As Object                          ' メールテンプレート（Dictionary）
    Dim subject As String                       ' 展開済み件名
    Dim body As String                          ' 展開済み本文
    Dim isHtml As Boolean                       ' HTMLメールか
    Dim model As Object                         ' プレースホルダ用モデル
    Dim toAddr As Variant                       ' 各宛先

    Set tmpl = M_Settings.GetTemplate(eventType)
    Set model = BuildModel(app, comment, newAppId)
    subject = ExpandPlaceholders(CStr(tmpl("subject")), model)
    body = ExpandPlaceholders(CStr(tmpl("body")), model)
    isHtml = CBool(tmpl("is_html"))

    For Each toAddr In recipients
        If Len(CStr(toAddr)) > 0 Then
            SendOne CStr(toAddr), subject, body, isHtml, app.Id, eventType
        End If
    Next toAddr
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendOne
' 機能       : 1件のメールを送信する。デバッグモード中はダイアログ表示のみ
' 引数       : toAddr, subject, body, isHtml, applicationId, eventType
'------------------------------------------------------------------------------
Private Sub SendOne(ByVal toAddr As String, ByVal subject As String, _
                    ByVal body As String, ByVal isHtml As Boolean, _
                    ByVal applicationId As String, ByVal eventType As String)
    ' --- デバッグモード: 実送信せずダイアログ表示のみ ---
    On Error Resume Next
    If M_Debug.IsDebugMode() Then
        M_Debug.ShowMailDialog toAddr, subject, body, isHtml
        M_Logger.AppendMail applicationId, eventType, toAddr, subject, body, _
                            "debug_skipped", ""
        Exit Sub
    End If
    On Error GoTo 0

    Dim method As String                        ' 送信方式: outlook / cdo
    Dim status As String                        ' 結果ステータス
    Dim errMsg As String                        ' エラーメッセージ

    method = LCase$(M_Settings.GetString("mail.method", "outlook"))
    On Error Resume Next
    Select Case method
        Case "outlook":  SendViaOutlook toAddr, subject, body, isHtml
        Case "cdo":      SendViaCdo toAddr, subject, body, isHtml
        Case Else:       SendViaOutlook toAddr, subject, body, isHtml
    End Select
    If Err.Number = 0 Then
        status = "success"
    Else
        status = "failed"
        errMsg = Err.Description
        Err.Clear
    End If
    On Error GoTo 0

    M_Logger.AppendMail applicationId, eventType, toAddr, subject, body, status, errMsg
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendViaOutlook
' 機能       : Outlook COM 経由でメールを送信する
'------------------------------------------------------------------------------
Private Sub SendViaOutlook(ByVal toAddr As String, ByVal subject As String, _
                            ByVal body As String, ByVal isHtml As Boolean)
    Dim ol As Object                            ' Outlook.Application
    Dim mail As Object                          ' MailItem
    Set ol = CreateObject("Outlook.Application")
    Set mail = ol.CreateItem(0)                 ' 0 = olMailItem
    With mail
        .To = toAddr
        .Subject = subject
        If isHtml Then
            .HTMLBody = body
        Else
            .Body = body
        End If
        .Send
    End With
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SendViaCdo
' 機能       : CDO（SMTP）経由でメールを送信する。設定は環境設定シートから取得
'------------------------------------------------------------------------------
Private Sub SendViaCdo(ByVal toAddr As String, ByVal subject As String, _
                        ByVal body As String, ByVal isHtml As Boolean)
    Dim msg As Object                           ' CDO.Message
    Dim conf As Object                          ' Configuration
    Const CDO_SCHEMA As String = "http://schemas.microsoft.com/cdo/configuration/"

    Set msg = CreateObject("CDO.Message")
    Set conf = CreateObject("CDO.Configuration")
    With conf.Fields
        .Item(CDO_SCHEMA & "sendusing") = 2     ' 2 = SMTP over network
        .Item(CDO_SCHEMA & "smtpserver") = M_Settings.GetString("mail.smtp_host", "")
        .Item(CDO_SCHEMA & "smtpserverport") = M_Settings.GetLong("mail.smtp_port", 25)
        If Len(M_Settings.GetString("mail.smtp_user", "")) > 0 Then
            .Item(CDO_SCHEMA & "smtpauthenticate") = 1
            .Item(CDO_SCHEMA & "sendusername") = M_Settings.GetString("mail.smtp_user", "")
            .Item(CDO_SCHEMA & "sendpassword") = M_Settings.GetString("mail.smtp_password", "")
        End If
        .Update
    End With
    With msg
        Set .Configuration = conf
        .From = M_Settings.GetString("mail.from_address", "noreply@example.com")
        .To = toAddr
        .subject = subject
        If isHtml Then
            .HTMLBody = body
        Else
            .TextBody = body
        End If
        .Send
    End With
End Sub

'------------------------------------------------------------------------------
' 関数: ExpandPlaceholders
' 機能 : テンプレート文字列のプレースホルダを model 値で置換する
' 引数 : template - "{xxx}" を含む文字列
'        model    - Scripting.Dictionary (key→value)
'------------------------------------------------------------------------------
Private Function ExpandPlaceholders(ByVal template As String, ByVal model As Object) As String
    Dim result As String                        ' 結果文字列
    Dim k As Variant                            ' プレースホルダキー
    result = template
    For Each k In model.Keys
        result = Replace(result, "{" & CStr(k) & "}", CStr(model(k)))
    Next k
    ExpandPlaceholders = result
End Function

'------------------------------------------------------------------------------
' 関数: BuildModel
' 機能 : プレースホルダ用のモデル（Dictionary）を構築する
'------------------------------------------------------------------------------
Private Function BuildModel(ByVal app As C_Application, ByVal comment As String, _
                             ByVal newAppId As String) As Object
    Dim m As Object                             ' プレースホルダ辞書
    Set m = CreateObject("Scripting.Dictionary")

    m("申請番号") = app.ApplicationNumber
    m("申請者氏名") = M_Application.GetApplicantName(app)
    m("申請種別") = "休暇申請"
    m("取得日From") = SafeDateFmt(app.LeaveDateFrom)
    m("取得日To") = SafeDateFmt(app.LeaveDateTo)
    m("フェーズ名") = M_Application.GetCurrentStepLabel(app)
    m("処理者氏名") = M_Application.GetUserDisplayName( _
        M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()))
    m("コメント") = comment
    m("ファイルパス") = M_Settings.GetString("file.shared_path", ThisWorkbook.FullName)
    m("申請ID") = app.Id
    m("新申請ID") = newAppId

    Set BuildModel = m
End Function

'------------------------------------------------------------------------------
' 関数: SafeDateFmt
' 機能 : 日付値を yyyy/mm/dd 形式に整形（空値は空文字）
'------------------------------------------------------------------------------
Private Function SafeDateFmt(ByVal v As Variant) As String
    If IsEmpty(v) Or IsNull(v) Then Exit Function
    On Error Resume Next
    SafeDateFmt = Format$(CDate(v), "yyyy/mm/dd")
    On Error GoTo 0
End Function
