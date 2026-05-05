Attribute VB_Name = "M_Application"
'==============================================================================
' モジュール: M_Application
' 概要      : 申請の CRUD（Load / Save / CloneAsDraft）と参照解決
'             申請リスト / 休暇詳細 / 決裁ルート / ユーザーマスタを横断
' 参照      : data-model.md
'==============================================================================
Option Explicit

' --- 申請リスト列番号 ---
Private Const APP_COL_ID As Long = 1
Private Const APP_COL_NUMBER As Long = 2
Private Const APP_COL_APPLICANT_ID As Long = 3
Private Const APP_COL_APPLICANT_NAME As Long = 4
Private Const APP_COL_TYPE As Long = 5
Private Const APP_COL_STATUS As Long = 6
Private Const APP_COL_CURRENT_STEP As Long = 7
Private Const APP_COL_PARENT_ID As Long = 8
Private Const APP_COL_IS_DELETED As Long = 9
Private Const APP_COL_SUBMITTED_AT As Long = 10
Private Const APP_COL_DECIDED_AT As Long = 11
Private Const APP_COL_CLOSED_AT As Long = 12
Private Const APP_COL_CLOSED_BY As Long = 13
Private Const APP_COL_CREATED_AT As Long = 14
Private Const APP_COL_UPDATED_AT As Long = 15

' --- 休暇詳細列番号 ---
Private Const LV_COL_ID As Long = 1
Private Const LV_COL_APPLICATION_ID As Long = 2
Private Const LV_COL_LEAVE_TYPE As Long = 3
Private Const LV_COL_TAKE_UNIT As Long = 4
Private Const LV_COL_DATE_FROM As Long = 5
Private Const LV_COL_DATE_TO As Long = 6
Private Const LV_COL_TIME_FROM As Long = 7
Private Const LV_COL_TIME_TO As Long = 8
Private Const LV_COL_TOTAL_MIN As Long = 9
Private Const LV_COL_TOTAL_DAYS As Long = 10
Private Const LV_COL_REASON As Long = 11
Private Const LV_COL_REMARKS As Long = 12

'------------------------------------------------------------------------------
' 関数: Load
' 機能 : 申請ID から C_Application を読み込んで返す
' 引数 : applicationId
' 戻値 : C_Application（見つからない場合は Nothing）
'------------------------------------------------------------------------------
Public Function Load(ByVal applicationId As String) As C_Application
    Dim wsApp As Worksheet                      ' 申請リスト
    Dim wsLeave As Worksheet                    ' 休暇詳細
    Dim row As Long                             ' 該当行
    Dim app As C_Application                    ' 戻り値

    Set wsApp = ThisWorkbook.Worksheets("申請リスト")
    row = M_Sheet.FindRowByValue(wsApp, APP_COL_ID, applicationId)
    If row = 0 Then Exit Function

    Set app = New C_Application
    With app
        .Id = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_ID).Value)
        .ApplicationNumber = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_NUMBER).Value)
        .ApplicantUserId = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_APPLICANT_ID).Value)
        .ApplicantDisplayName = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_APPLICANT_NAME).Value)
        .ApplicationType = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_TYPE).Value)
        .Status = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_STATUS).Value)
        .CurrentStepOrder = CLng(Val(M_Util.SafeCStr(wsApp.Cells(row, APP_COL_CURRENT_STEP).Value)))
        .ParentApplicationId = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_PARENT_ID).Value)
        .IsDeleted = M_Util.StrToBool(wsApp.Cells(row, APP_COL_IS_DELETED).Value)
        .SubmittedAt = M_Util.SafeCDate(wsApp.Cells(row, APP_COL_SUBMITTED_AT).Value)
        .DecidedAt = M_Util.SafeCDate(wsApp.Cells(row, APP_COL_DECIDED_AT).Value)
        .ClosedAt = M_Util.SafeCDate(wsApp.Cells(row, APP_COL_CLOSED_AT).Value)
        .ClosedByUserId = M_Util.SafeCStr(wsApp.Cells(row, APP_COL_CLOSED_BY).Value)
    End With

    ' 休暇詳細を併せて読み込む
    On Error Resume Next
    Set wsLeave = ThisWorkbook.Worksheets("休暇詳細")
    On Error GoTo 0
    If Not wsLeave Is Nothing Then LoadLeaveDetail wsLeave, app

    ' ルートを解決
    app.RouteId = ResolveRouteId(app.ApplicantUserId)

    Set Load = app
End Function

'------------------------------------------------------------------------------
' プロシージャ: LoadLeaveDetail
' 機能       : 休暇詳細シートから対応する行を読み込み、C_Application に展開する
'------------------------------------------------------------------------------
Private Sub LoadLeaveDetail(ByVal wsLeave As Worksheet, ByVal app As C_Application)
    Dim row As Long
    row = M_Sheet.FindRowByValue(wsLeave, LV_COL_APPLICATION_ID, app.Id)
    If row = 0 Then Exit Sub

    With app
        .LeaveType = M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_LEAVE_TYPE).Value)
        .TakeUnit = M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_TAKE_UNIT).Value)
        .LeaveDateFrom = M_Util.SafeCDate(wsLeave.Cells(row, LV_COL_DATE_FROM).Value)
        .LeaveDateTo = M_Util.SafeCDate(wsLeave.Cells(row, LV_COL_DATE_TO).Value)
        .LeaveTimeFrom = wsLeave.Cells(row, LV_COL_TIME_FROM).Value
        .LeaveTimeTo = wsLeave.Cells(row, LV_COL_TIME_TO).Value
        .TotalMinutes = CLng(Val(M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_TOTAL_MIN).Value)))
        .TotalDays = CDbl(Val(M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_TOTAL_DAYS).Value)))
        .Reason = M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_REASON).Value)
        .Remarks = M_Util.SafeCStr(wsLeave.Cells(row, LV_COL_REMARKS).Value)
    End With
End Sub

'------------------------------------------------------------------------------
' プロシージャ: Save
' 機能       : C_Application を申請リスト＋休暇詳細に保存する
'              既存IDがあれば更新、無ければ新規追加
'------------------------------------------------------------------------------
Public Sub Save(ByVal app As C_Application)
    Dim wsApp As Worksheet
    Dim wsLeave As Worksheet
    Dim row As Long
    Dim isNew As Boolean                        ' 新規追加か更新かの判定

    Set wsApp = ThisWorkbook.Worksheets("申請リスト")

    If Len(app.Id) = 0 Then app.Id = M_Util.NewGuid()
    row = M_Sheet.FindRowByValue(wsApp, APP_COL_ID, app.Id)
    isNew = (row = 0)
    If isNew Then
        app.CreatedAt = Now
    End If
    app.UpdatedAt = Now

    Dim oldState As Boolean
    M_Sheet.UnprotectFor wsApp, oldState
    On Error GoTo Cleanup

    If isNew Then
        row = wsApp.Cells(wsApp.Rows.Count, APP_COL_ID).End(xlUp).Row + 1
        If row < 2 Then row = 2
    End If

    ' 表示名が未解決ならユーザーマスタから補完
    If Len(app.ApplicantDisplayName) = 0 Then
        app.ApplicantDisplayName = GetUserDisplayName(app.ApplicantUserId)
    End If

    With wsApp
        .Cells(row, APP_COL_ID).Value = app.Id
        .Cells(row, APP_COL_NUMBER).Value = app.ApplicationNumber
        .Cells(row, APP_COL_APPLICANT_ID).Value = app.ApplicantUserId
        .Cells(row, APP_COL_APPLICANT_NAME).Value = app.ApplicantDisplayName
        .Cells(row, APP_COL_TYPE).Value = app.ApplicationType
        .Cells(row, APP_COL_STATUS).Value = app.Status
        .Cells(row, APP_COL_CURRENT_STEP).Value = app.CurrentStepOrder
        .Cells(row, APP_COL_PARENT_ID).Value = app.ParentApplicationId
        .Cells(row, APP_COL_IS_DELETED).Value = M_Util.BoolToStr(app.IsDeleted)
        .Cells(row, APP_COL_SUBMITTED_AT).Value = NullIfEmpty(app.SubmittedAt)
        .Cells(row, APP_COL_DECIDED_AT).Value = NullIfEmpty(app.DecidedAt)
        .Cells(row, APP_COL_CLOSED_AT).Value = NullIfEmpty(app.ClosedAt)
        .Cells(row, APP_COL_CLOSED_BY).Value = app.ClosedByUserId
        .Cells(row, APP_COL_CREATED_AT).Value = app.CreatedAt
        .Cells(row, APP_COL_UPDATED_AT).Value = app.UpdatedAt
    End With

Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    M_Sheet.ReprotectIf wsApp, oldState
    If errSaved <> 0 Then Err.Raise errSaved, , errMsg

    ' 休暇詳細
    On Error Resume Next
    Set wsLeave = ThisWorkbook.Worksheets("休暇詳細")
    On Error GoTo 0
    If Not wsLeave Is Nothing Then SaveLeaveDetail wsLeave, app
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SaveLeaveDetail
' 機能       : 休暇詳細を保存（無ければ追加、あれば上書き）
'------------------------------------------------------------------------------
Private Sub SaveLeaveDetail(ByVal ws As Worksheet, ByVal app As C_Application)
    Dim row As Long
    Dim oldState As Boolean
    Dim leaveId As String
    row = M_Sheet.FindRowByValue(ws, LV_COL_APPLICATION_ID, app.Id)
    If row = 0 Then leaveId = M_Util.NewGuid()

    M_Sheet.UnprotectFor ws, oldState
    On Error GoTo Cleanup
    If row = 0 Then
        row = ws.Cells(ws.Rows.Count, LV_COL_ID).End(xlUp).Row + 1
        If row < 2 Then row = 2
        ws.Cells(row, LV_COL_ID).Value = leaveId
        ws.Cells(row, LV_COL_APPLICATION_ID).Value = app.Id
    End If
    With ws
        .Cells(row, LV_COL_LEAVE_TYPE).Value = app.LeaveType
        .Cells(row, LV_COL_TAKE_UNIT).Value = app.TakeUnit
        .Cells(row, LV_COL_DATE_FROM).Value = NullIfEmpty(app.LeaveDateFrom)
        .Cells(row, LV_COL_DATE_TO).Value = NullIfEmpty(app.LeaveDateTo)
        .Cells(row, LV_COL_TIME_FROM).Value = NullIfEmpty(app.LeaveTimeFrom)
        .Cells(row, LV_COL_TIME_TO).Value = NullIfEmpty(app.LeaveTimeTo)
        .Cells(row, LV_COL_TOTAL_MIN).Value = app.TotalMinutes
        .Cells(row, LV_COL_TOTAL_DAYS).Value = app.TotalDays
        .Cells(row, LV_COL_REASON).Value = app.Reason
        .Cells(row, LV_COL_REMARKS).Value = app.Remarks
    End With
Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    M_Sheet.ReprotectIf ws, oldState
    If errSaved <> 0 Then Err.Raise errSaved, , errMsg
End Sub

'------------------------------------------------------------------------------
' 関数: CloneAsDraft
' 機能 : 既存申請の内容を複製した新規 draft を作成して返す（差し戻し用）
'------------------------------------------------------------------------------
Public Function CloneAsDraft(ByVal app As C_Application) As C_Application
    Set CloneAsDraft = app.Clone()
End Function

'------------------------------------------------------------------------------
' 関数: ResolveRouteId
' 機能 : 申請者IDからその申請者の決裁ルートID を返す
'        無い場合はテナント共通ルート、それも無ければ空文字
'------------------------------------------------------------------------------
Public Function ResolveRouteId(ByVal applicantUserId As String) As String
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("決裁ルート")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long
    Dim r As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 3).Value), applicantUserId, vbTextCompare) = 0 Then
            If M_Util.StrToBool(ws.Cells(r, 4).Value) Then
                ResolveRouteId = M_Util.SafeCStr(ws.Cells(r, 1).Value)
                Exit Function
            End If
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: GetStep
' 機能 : 指定ルートのN番目のステップを C_RouteStep として返す
'------------------------------------------------------------------------------
Public Function GetStep(ByVal routeId As String, ByVal stepOrder As Long) As C_RouteStep
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("決裁ルートステップ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 2).Value), routeId, vbTextCompare) = 0 Then
            If CLng(Val(M_Util.SafeCStr(ws.Cells(r, 3).Value))) = stepOrder Then
                Dim s As C_RouteStep
                Set s = New C_RouteStep
                s.StepId = M_Util.SafeCStr(ws.Cells(r, 1).Value)
                s.RouteId = M_Util.SafeCStr(ws.Cells(r, 2).Value)
                s.StepOrder = stepOrder
                s.StepType = M_Util.SafeCStr(ws.Cells(r, 4).Value)
                s.AssigneeUserId = M_Util.SafeCStr(ws.Cells(r, 5).Value)
                s.AssigneeDisplayName = M_Util.SafeCStr(ws.Cells(r, 6).Value)
                s.AssigneeEmail = M_Util.SafeCStr(ws.Cells(r, 7).Value)
                Set GetStep = s
                Exit Function
            End If
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: CountSteps
' 機能 : 指定ルートのステップ総数を返す
'------------------------------------------------------------------------------
Public Function CountSteps(ByVal routeId As String) As Long
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("決裁ルートステップ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long, cnt As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 2).Value), routeId, vbTextCompare) = 0 Then
            cnt = cnt + 1
        End If
    Next r
    CountSteps = cnt
End Function

'------------------------------------------------------------------------------
' 関数: GetStepType
' 機能 : ルートのN番目のステップ種別を返す
'------------------------------------------------------------------------------
Public Function GetStepType(ByVal routeId As String, ByVal stepOrder As Long) As String
    Dim s As C_RouteStep
    Set s = GetStep(routeId, stepOrder)
    If s Is Nothing Then GetStepType = "approval" Else GetStepType = s.StepType
End Function

'------------------------------------------------------------------------------
' 関数: GetUserDisplayName
' 機能 : ユーザーIDから表示名を解決する
'------------------------------------------------------------------------------
Public Function GetUserDisplayName(ByVal userId As String) As String
    If Len(userId) = 0 Then Exit Function

    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim row As Long
    row = M_Sheet.FindRowByValue(ws, 1, userId)
    If row = 0 Then Exit Function
    GetUserDisplayName = M_Util.SafeCStr(ws.Cells(row, 4).Value)
End Function

'------------------------------------------------------------------------------
' 関数: GetUserEmail
' 機能 : ユーザーIDからメールアドレスを解決する
'------------------------------------------------------------------------------
Public Function GetUserEmail(ByVal userId As String) As String
    If Len(userId) = 0 Then Exit Function
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function
    Dim row As Long
    row = M_Sheet.FindRowByValue(ws, 1, userId)
    If row = 0 Then Exit Function
    GetUserEmail = M_Util.SafeCStr(ws.Cells(row, 5).Value)
End Function

'------------------------------------------------------------------------------
' 関数: GetApplicantEmail
' 機能 : 申請オブジェクトから申請者のメールアドレスを解決する
'------------------------------------------------------------------------------
Public Function GetApplicantEmail(ByVal app As C_Application) As String
    GetApplicantEmail = GetUserEmail(app.ApplicantUserId)
End Function

'------------------------------------------------------------------------------
' 関数: GetApplicantName
' 機能 : 申請者の表示名を取得する
'------------------------------------------------------------------------------
Public Function GetApplicantName(ByVal app As C_Application) As String
    If Len(app.ApplicantDisplayName) > 0 Then
        GetApplicantName = app.ApplicantDisplayName
    Else
        GetApplicantName = GetUserDisplayName(app.ApplicantUserId)
    End If
End Function

'------------------------------------------------------------------------------
' 関数: GetCurrentStepLabel
' 機能 : 現在ステップの種別ラベル（合議/承認/決裁）を返す
'------------------------------------------------------------------------------
Public Function GetCurrentStepLabel(ByVal app As C_Application) As String
    Select Case GetStepType(app.RouteId, app.CurrentStepOrder)
        Case "consulted":  GetCurrentStepLabel = "合議"
        Case "approval":   GetCurrentStepLabel = "承認"
        Case "decision":   GetCurrentStepLabel = "決裁"
        Case Else:         GetCurrentStepLabel = ""
    End Select
End Function

'------------------------------------------------------------------------------
' 関数: GetInvolvedEmails
' 機能 : 当該申請に関与済みのステップ担当者＋環境設定者のメール一覧を返す
'        取り消し通知などで使用
'------------------------------------------------------------------------------
Public Function GetInvolvedEmails(ByVal app As C_Application) As Collection
    Dim col As Collection
    Set col = New Collection

    ' 関与済みステップ（操作ログ）
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("操作ログ")
    On Error GoTo 0
    If Not ws Is Nothing Then
        Dim lastRow As Long, r As Long
        Dim seen As Object
        Set seen = CreateObject("Scripting.Dictionary")
        lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
        For r = 2 To lastRow
            If StrComp(M_Util.SafeCStr(ws.Cells(r, 2).Value), app.Id, vbTextCompare) = 0 Then
                Dim uid As String
                uid = M_Util.SafeCStr(ws.Cells(r, 5).Value)
                If Len(uid) > 0 And Not seen.Exists(uid) Then
                    seen(uid) = True
                    Dim em As String: em = GetUserEmail(uid)
                    If Len(em) > 0 Then col.Add em
                End If
            End If
        Next r
    End If

    ' 環境設定者
    Dim adminEmails As Variant
    adminEmails = M_Settings.GetAdminEmails()
    Dim i As Long
    If IsArray(adminEmails) Then
        For i = LBound(adminEmails) To UBound(adminEmails)
            col.Add CStr(adminEmails(i))
        Next i
    End If

    Set GetInvolvedEmails = col
End Function

'------------------------------------------------------------------------------
' 関数: NullIfEmpty
' 機能 : Empty/Null/0 の値はセル書込時に空にする（誤って 1900-01-00 が入るのを防止）
'------------------------------------------------------------------------------
Private Function NullIfEmpty(ByVal v As Variant) As Variant
    If IsEmpty(v) Or IsNull(v) Then
        NullIfEmpty = ""
    ElseIf VarType(v) = vbDate Then
        If v = 0 Then NullIfEmpty = "" Else NullIfEmpty = v
    Else
        NullIfEmpty = v
    End If
End Function
