Attribute VB_Name = "M_Workflow"
'==============================================================================
' モジュール: M_Workflow
' 概要      : 申請ステータスの状態遷移（提出/承認/差戻/決裁/取消/クローズ）
'             各操作の前後で認証・ログ記録・通知を一貫して実施する
' 参照      : basic-design.md §6, detail-design.md §2.3
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: Submit
' 機能       : draft 状態の申請を提出して in_progress(step=1) に遷移させる
' 引数       : applicationId
' 処理の流れ : 認証 → 番号採番 → 状態更新 → ログ記録 → ステップ1担当者へ通知
'------------------------------------------------------------------------------
Public Sub Submit(ByVal applicationId As String)
    If Not M_Auth.RequireAuth(AuthLevel_Decision) Then Exit Sub

    Dim app As C_Application                    ' 対象申請
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then
        MsgBox "申請が見つかりません: " & applicationId, vbExclamation
        Exit Sub
    End If

    If app.Status <> "draft" Then
        MsgBox "draft 以外の申請は提出できません（現在: " & app.Status & "）", vbExclamation
        Exit Sub
    End If

    ' 番号採番（提出時のみ採番）
    If Len(app.ApplicationNumber) = 0 Then
        app.ApplicationNumber = M_Util.GenApplicationNumber()
    End If

    app.Status = "in_progress"
    app.CurrentStepOrder = 1
    app.SubmittedAt = Now

    M_Application.Save app
    M_Logger.Append app.Id, 0, "decision", _
                    M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()), _
                    "submitted", False, ""

    ' ステップ1担当者へ通知
    Dim step1 As C_RouteStep
    Set step1 = M_Application.GetStep(app.RouteId, 1)
    If Not step1 Is Nothing Then
        M_Notification.Send "submitted", app, Array(step1.AssigneeEmail), ""
    End If
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Approve
' 機能       : 現ステップを承認する。次ステップ担当者に通知。
'              最終ステップなら自動的に Decide へ
' 引数       : applicationId, comment（任意のコメント）
'------------------------------------------------------------------------------
Public Sub Approve(ByVal applicationId As String, ByVal comment As String)
    If Not M_Auth.RequireAuth(AuthLevel_Decision) Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then Exit Sub
    If Not AssertActive(app) Then Exit Sub

    Dim isProxy As Boolean                      ' 代行操作判定
    isProxy = M_Auth.IsAuthorized(AuthLevel_Admin) And Not IsCurrentStepAssignee(app)

    Dim totalSteps As Long                      ' ルートのステップ総数
    totalSteps = M_Application.CountSteps(app.RouteId)

    M_Logger.Append app.Id, app.CurrentStepOrder, _
                    M_Application.GetStepType(app.RouteId, app.CurrentStepOrder), _
                    M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()), _
                    "approved", isProxy, comment

    ' 最終ステップなら決裁
    If app.CurrentStepOrder >= totalSteps Then
        DecideInternal app, comment, isProxy
        Exit Sub
    End If

    app.CurrentStepOrder = app.CurrentStepOrder + 1
    M_Application.Save app

    Dim nextStep As C_RouteStep
    Set nextStep = M_Application.GetStep(app.RouteId, app.CurrentStepOrder)
    If Not nextStep Is Nothing Then
        M_Notification.Send "step_approved", app, Array(nextStep.AssigneeEmail), ""
    End If
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Decide
' 機能       : 最終ステップで決裁を実行する（公開API）
' 引数       : applicationId, comment
' 備考       : 通常は Approve から自動遷移するため直接呼び出すことは少ない
'------------------------------------------------------------------------------
Public Sub Decide(ByVal applicationId As String, ByVal comment As String)
    If Not M_Auth.RequireAuth(AuthLevel_Decision) Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then Exit Sub
    If Not AssertActive(app) Then Exit Sub

    Dim isProxy As Boolean
    isProxy = M_Auth.IsAuthorized(AuthLevel_Admin) And Not IsCurrentStepAssignee(app)
    DecideInternal app, comment, isProxy
End Sub

'------------------------------------------------------------------------------
' プロシージャ: DecideInternal
' 機能       : 決裁の実体処理（Approve からも呼ばれる）
'------------------------------------------------------------------------------
Private Sub DecideInternal(ByVal app As C_Application, ByVal comment As String, _
                            ByVal isProxy As Boolean)
    app.Status = "decided"
    app.DecidedAt = Now
    M_Application.Save app

    M_Logger.Append app.Id, app.CurrentStepOrder, "decision", _
                    M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()), _
                    "decided", isProxy, comment

    ' 申請者 + テナントの環境設定者全員へ通知
    Dim recipients As Collection
    Set recipients = New Collection
    Dim applicantEmail As String
    applicantEmail = M_Application.GetApplicantEmail(app)
    If Len(applicantEmail) > 0 Then recipients.Add applicantEmail

    Dim adminEmails As Variant
    adminEmails = M_Settings.GetAdminEmails()
    Dim i As Long
    If IsArray(adminEmails) Then
        For i = LBound(adminEmails) To UBound(adminEmails)
            recipients.Add CStr(adminEmails(i))
        Next i
    End If

    M_Notification.SendMany "decided", app, recipients, comment
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Reject
' 機能       : 差し戻しを実行する
'              元行をソフトデリート＋status=rejected、内容コピーで新 draft 作成
' 引数       : applicationId, comment（必須）
'------------------------------------------------------------------------------
Public Sub Reject(ByVal applicationId As String, ByVal comment As String)
    If Trim$(comment) = "" Then
        MsgBox "差し戻しコメントは必須です", vbExclamation
        Exit Sub
    End If
    If Not M_Auth.RequireAuth(AuthLevel_Decision) Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then Exit Sub
    If Not AssertActive(app) Then Exit Sub

    Dim isProxy As Boolean
    isProxy = M_Auth.IsAuthorized(AuthLevel_Admin) And Not IsCurrentStepAssignee(app)

    ' 1) 元行をソフトデリート
    app.Status = "rejected"
    app.IsDeleted = True
    M_Application.Save app

    M_Logger.Append app.Id, app.CurrentStepOrder, _
                    M_Application.GetStepType(app.RouteId, app.CurrentStepOrder), _
                    M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()), _
                    "rejected", isProxy, comment

    ' 2) 新規 draft を複製作成
    Dim newApp As C_Application
    Set newApp = M_Application.CloneAsDraft(app)
    M_Application.Save newApp

    ' 3) 申請者へ通知（新申請ID付き）
    Dim applicantEmail As String
    applicantEmail = M_Application.GetApplicantEmail(app)
    If Len(applicantEmail) > 0 Then
        M_Notification.SendWithNewApp "rejected", app, Array(applicantEmail), comment, newApp.Id
    End If
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Cancel
' 機能       : 申請を取り消す（ソフトデリート）
' 引数       : applicationId
' 備考       : 申請者本人または環境設定者のみ可
'------------------------------------------------------------------------------
Public Sub Cancel(ByVal applicationId As String)
    If Not M_Auth.RequireAuth(AuthLevel_Decision) Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then Exit Sub
    If Not AssertActive(app) Then Exit Sub

    Dim currentUser As String
    currentUser = M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName())

    If StrComp(app.ApplicantUserId, currentUser, vbTextCompare) <> 0 _
       And Not M_Auth.IsAuthorized(AuthLevel_Admin) Then
        MsgBox "取り消し権限がありません", vbExclamation
        Exit Sub
    End If

    app.Status = "cancelled"
    app.IsDeleted = True
    M_Application.Save app

    M_Logger.Append app.Id, -1, "decision", currentUser, "cancelled", False, ""

    ' 関与済み担当者＋環境設定者へ通知
    Dim recipients As Collection
    Set recipients = M_Application.GetInvolvedEmails(app)
    M_Notification.SendMany "cancelled", app, recipients, ""
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Close_
' 機能       : 決裁済み申請をクローズ処理して closed に遷移させる
'              （環境設定者のみ実行可）
' 引数       : applicationId
' 備考       : Close は VBA 予約語のためアンダースコア付き名称を使用
'------------------------------------------------------------------------------
Public Sub Close_(ByVal applicationId As String)
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(applicationId)
    If app Is Nothing Then Exit Sub

    If app.Status <> "decided" Then
        MsgBox "decided 状態のみクローズできます（現在: " & app.Status & "）", vbExclamation
        Exit Sub
    End If

    Dim currentUser As String
    currentUser = M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName())

    app.Status = "closed"
    app.ClosedAt = Now
    app.ClosedByUserId = currentUser
    M_Application.Save app

    M_Logger.Append app.Id, -1, "decision", currentUser, "closed", True, ""

    Dim applicantEmail As String
    applicantEmail = M_Application.GetApplicantEmail(app)
    If Len(applicantEmail) > 0 Then
        M_Notification.Send "closed", app, Array(applicantEmail), ""
    End If
End Sub

'------------------------------------------------------------------------------
' 関数: AssertActive
' 機能 : 申請がアクティブ（処理可能）か検証する
'        ソフトデリート/完了済み/取消済みなら警告して False を返す
'------------------------------------------------------------------------------
Private Function AssertActive(ByVal app As C_Application) As Boolean
    If app.IsDeleted Then
        MsgBox "この申請はソフトデリート済みです", vbExclamation
        Exit Function
    End If
    Select Case app.Status
        Case "draft", "in_progress", "decided"
            AssertActive = True
        Case Else
            MsgBox "現在のステータスでは操作できません: " & app.Status, vbExclamation
    End Select
End Function

'------------------------------------------------------------------------------
' 関数: IsCurrentStepAssignee
' 機能 : 現在ログインユーザーが現ステップの担当者か判定する
'------------------------------------------------------------------------------
Public Function IsCurrentStepAssignee(ByVal app As C_Application) As Boolean
    Dim s As C_RouteStep
    Set s = M_Application.GetStep(app.RouteId, app.CurrentStepOrder)
    If s Is Nothing Then Exit Function
    Dim currentUser As String
    currentUser = M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName())
    IsCurrentStepAssignee = (StrComp(s.AssigneeUserId, currentUser, vbTextCompare) = 0)
End Function
