VERSION 5.00
Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F_ApplicationCard
   Caption         =   "休暇申請カード"
   ClientHeight    =   8400
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   7800
   OleObjectBlob   =   "F_ApplicationCard.frx":0000
   StartUpPosition =   1  'オーナー フォームの中央
End
Attribute VB_Name = "F_ApplicationCard"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
'==============================================================================
' UserForm: F_ApplicationCard
' 概要    : 休暇申請のカード入力フォーム
'           ShowNew()  / ShowEdit(appId) で表示し、保存された application_id を返す
'           （キャンセル時は空文字）
' 備考    : 必要なコントロール
'           - ComboBox      : cboApplicant, cboTimeFrom, cboTimeTo
'           - Label         : lblDept, lblTotalTime, lblRemaining
'           - OptionButton  : optLeaveAnnual, optTakeHour, optTakeDay
'           - TextBox       : txtDateFrom, txtDateTo (yyyy/mm/dd 入力),
'                             txtReason (Multiline=True), txtRemarks (Multiline=True)
'           - CommandButton : btnDraft, btnSubmit, btnCancel
'==============================================================================
Option Explicit

Private m_mode As String                        ' "new" / "edit"
Private m_applicationId As String               ' 編集時の対象ID
Private m_resultId As String                    ' 戻り値（保存した application_id）
Private m_isDirty As Boolean                    ' 編集状態フラグ

'------------------------------------------------------------------------------
' 関数: ShowNew
' 機能 : 新規入力モードでフォームを表示する
' 戻値 : 保存された application_id（キャンセル時は空文字）
'------------------------------------------------------------------------------
Public Function ShowNew() As String
    m_mode = "new"
    m_applicationId = ""
    m_resultId = ""
    Me.Show vbModal
    ShowNew = m_resultId
End Function

'------------------------------------------------------------------------------
' 関数: ShowEdit
' 機能 : 既存申請の編集モードでフォームを表示する
'        編集可能なのは draft / rejected の場合のみ
' 戻値 : 保存された application_id（キャンセル時は空文字）
'------------------------------------------------------------------------------
Public Function ShowEdit(ByVal appId As String) As String
    m_mode = "edit"
    m_applicationId = appId
    m_resultId = ""
    Me.Show vbModal
    ShowEdit = m_resultId
End Function

'------------------------------------------------------------------------------
' イベント: UserForm_Initialize
' 機能    : 初期化。コントロール初期値を設定し、編集モード時はデータを読み込む
'------------------------------------------------------------------------------
Private Sub UserForm_Initialize()
    On Error Resume Next
    LoadApplicantList
    LoadTimeDropdowns
    Me.optLeaveAnnual.Value = True
    Me.optTakeHour.Value = True
    Me.txtDateFrom.Text = Format$(Date, "yyyy/mm/dd")
    Me.txtDateTo.Text = Format$(Date, "yyyy/mm/dd")
    Me.lblTotalTime.caption = "取得時間: -"
    Me.lblRemaining.caption = "現在の休暇残: -"
    Me.lblDept.caption = "所属: -"

    If m_mode = "edit" And Len(m_applicationId) > 0 Then
        LoadFromApplication m_applicationId
    End If

    UpdateTimeFieldEnabled
    UpdateTotalTimeLabel
    m_isDirty = False
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' プロシージャ: LoadApplicantList
' 機能       : ユーザーマスタからアクティブなユーザーを cboApplicant にロードする
'------------------------------------------------------------------------------
Private Sub LoadApplicantList()
    Dim ws As Worksheet                         ' ユーザーマスタ
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Sub

    Me.cboApplicant.Clear
    Me.cboApplicant.ColumnCount = 2             ' 表示列: display_name, 隠し列: user_id
    Me.cboApplicant.ColumnWidths = "120;0"

    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        ' J列(10) is_active が TRUE のものだけ
        If CBool(ws.Cells(r, 10).Value) Then
            Me.cboApplicant.AddItem
            Me.cboApplicant.List(Me.cboApplicant.ListCount - 1, 0) = M_Util.SafeCStr(ws.Cells(r, 4).Value) ' display_name
            Me.cboApplicant.List(Me.cboApplicant.ListCount - 1, 1) = M_Util.SafeCStr(ws.Cells(r, 1).Value) ' user_id
        End If
    Next r

    ' 初期選択は Windows ログインユーザー
    Dim defaultUserId As String
    defaultUserId = M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName())
    SelectApplicantByUserId defaultUserId
End Sub

'------------------------------------------------------------------------------
' プロシージャ: LoadTimeDropdowns
' 機能       : 時刻ドロップダウンを15分単位でロードする（00:00〜23:45）
'------------------------------------------------------------------------------
Private Sub LoadTimeDropdowns()
    Me.cboTimeFrom.Clear
    Me.cboTimeTo.Clear
    Dim h As Long, m As Long, s As String
    For h = 0 To 23
        For m = 0 To 45 Step 15
            s = Format$(h, "00") & ":" & Format$(m, "00")
            Me.cboTimeFrom.AddItem s
            Me.cboTimeTo.AddItem s
        Next m
    Next h
    Me.cboTimeFrom.Text = "09:00"
    Me.cboTimeTo.Text = "10:00"
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SelectApplicantByUserId
' 機能       : cboApplicant の選択を user_id で指定する
'------------------------------------------------------------------------------
Private Sub SelectApplicantByUserId(ByVal userId As String)
    If Len(userId) = 0 Then Exit Sub
    Dim i As Long
    For i = 0 To Me.cboApplicant.ListCount - 1
        If StrComp(Me.cboApplicant.List(i, 1), userId, vbBinaryCompare) = 0 Then
            Me.cboApplicant.ListIndex = i
            Exit For
        End If
    Next i
End Sub

'------------------------------------------------------------------------------
' プロシージャ: LoadFromApplication
' 機能       : 既存申請を読み込んでフォームに反映する（編集モード）
'------------------------------------------------------------------------------
Private Sub LoadFromApplication(ByVal appId As String)
    Dim app As C_Application
    Set app = M_Application.Load(appId)
    If app Is Nothing Then
        MsgBox "申請が見つかりません: " & appId, vbExclamation
        Exit Sub
    End If
    If app.Status <> "draft" And app.Status <> "rejected" Then
        MsgBox "この申請は編集できません（ステータス: " & app.Status & "）", vbExclamation
        Me.Hide
        Exit Sub
    End If

    SelectApplicantByUserId app.ApplicantUserId
    Me.optTakeHour.Value = (app.TakeUnit = "hour")
    Me.optTakeDay.Value = (app.TakeUnit = "day")
    If IsDate(app.LeaveDateFrom) Then Me.txtDateFrom.Text = Format$(app.LeaveDateFrom, "yyyy/mm/dd")
    If IsDate(app.LeaveDateTo) Then Me.txtDateTo.Text = Format$(app.LeaveDateTo, "yyyy/mm/dd")
    If IsDate(app.LeaveTimeFrom) Then Me.cboTimeFrom.Text = Format$(app.LeaveTimeFrom, "hh:nn")
    If IsDate(app.LeaveTimeTo) Then Me.cboTimeTo.Text = Format$(app.LeaveTimeTo, "hh:nn")
    Me.txtReason.Text = M_Util.SafeCStr(app.Reason)
    Me.txtRemarks.Text = M_Util.SafeCStr(app.Remarks)
End Sub

'------------------------------------------------------------------------------
' イベント: cboApplicant_Change
' 機能    : 申請者選択時に部署と残日数を更新
'------------------------------------------------------------------------------
Private Sub cboApplicant_Change()
    On Error Resume Next
    m_isDirty = True
    Dim userId As String
    userId = GetSelectedApplicantUserId()
    Me.lblDept.caption = "所属: " & GetUserDepartment(userId)

    Dim remDays As Double
    remDays = M_LeaveBalance.GetRemaining(userId, Date)
    Me.lblRemaining.caption = "現在の休暇残: " & Format$(remDays, "0.00") & "日"
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' 関数: GetSelectedApplicantUserId
' 機能 : cboApplicant から選択中ユーザーの user_id を返す
'------------------------------------------------------------------------------
Private Function GetSelectedApplicantUserId() As String
    If Me.cboApplicant.ListIndex < 0 Then Exit Function
    GetSelectedApplicantUserId = M_Util.SafeCStr(Me.cboApplicant.List(Me.cboApplicant.ListIndex, 1))
End Function

'------------------------------------------------------------------------------
' 関数: GetUserDepartment
' 機能 : ユーザーマスタから department を取得（F列=6）
'------------------------------------------------------------------------------
Private Function GetUserDepartment(ByVal userId As String) As String
    If Len(userId) = 0 Then Exit Function
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, 1).Value), userId, vbBinaryCompare) = 0 Then
            GetUserDepartment = M_Util.SafeCStr(ws.Cells(r, 6).Value)
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' イベント: 取得単位ラジオボタン
' 機能    : 時間取得/日取得切替で時刻入力欄の有効/無効を切替
'------------------------------------------------------------------------------
Private Sub optTakeHour_Click()
    m_isDirty = True
    UpdateTimeFieldEnabled
    UpdateTotalTimeLabel
End Sub

Private Sub optTakeDay_Click()
    m_isDirty = True
    UpdateTimeFieldEnabled
    UpdateTotalTimeLabel
End Sub

'------------------------------------------------------------------------------
' プロシージャ: UpdateTimeFieldEnabled
' 機能       : 時間取得時のみ時刻 ComboBox を有効化
'------------------------------------------------------------------------------
Private Sub UpdateTimeFieldEnabled()
    Dim isHour As Boolean
    isHour = Me.optTakeHour.Value
    Me.cboTimeFrom.Enabled = isHour
    Me.cboTimeTo.Enabled = isHour
End Sub

'------------------------------------------------------------------------------
' イベント: 日付・時刻変更時
' 機能    : 取得時間ラベルを再計算
'------------------------------------------------------------------------------
Private Sub txtDateFrom_Change()
    m_isDirty = True
    UpdateTotalTimeLabel
End Sub

Private Sub txtDateTo_Change()
    m_isDirty = True
    UpdateTotalTimeLabel
End Sub

Private Sub cboTimeFrom_Change()
    m_isDirty = True
    UpdateTotalTimeLabel
End Sub

Private Sub cboTimeTo_Change()
    m_isDirty = True
    UpdateTotalTimeLabel
End Sub

Private Sub txtReason_Change()
    m_isDirty = True
End Sub

Private Sub txtRemarks_Change()
    m_isDirty = True
End Sub

'------------------------------------------------------------------------------
' プロシージャ: UpdateTotalTimeLabel
' 機能       : 取得時間ラベルを現在の入力値から計算して表示
'------------------------------------------------------------------------------
Private Sub UpdateTotalTimeLabel()
    On Error Resume Next
    Dim minutes As Long
    minutes = CalcTotalMinutes()
    If minutes <= 0 Then
        Me.lblTotalTime.caption = "取得時間: -"
    ElseIf Me.optTakeHour.Value Then
        Me.lblTotalTime.caption = "取得時間: " & (minutes \ 60) & "時間" & Format$(minutes Mod 60, "00") & "分"
    Else
        Dim wpd As Long
        wpd = M_Settings.GetLong("leave.work_minutes_per_day", 465)
        Me.lblTotalTime.caption = "取得時間: " & Format$(minutes / wpd, "0.00") & "日"
    End If
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' 関数: CalcTotalMinutes
' 機能 : 現在のフォーム入力値から取得分数を計算
'------------------------------------------------------------------------------
Private Function CalcTotalMinutes() As Long
    Dim dFrom As Variant, dTo As Variant
    dFrom = ParseDate(Me.txtDateFrom.Text)
    dTo = ParseDate(Me.txtDateTo.Text)
    If IsEmpty(dFrom) Or IsEmpty(dTo) Then Exit Function

    If Me.optTakeHour.Value Then
        Dim tFrom As Variant, tTo As Variant
        tFrom = ParseTime(Me.cboTimeFrom.Text)
        tTo = ParseTime(Me.cboTimeTo.Text)
        If IsEmpty(tFrom) Or IsEmpty(tTo) Then Exit Function
        If CDate(tTo) <= CDate(tFrom) Then Exit Function
        CalcTotalMinutes = CLng((CDate(tTo) - CDate(tFrom)) * 24 * 60)
    Else
        Dim days As Long
        days = CLng(CDate(dTo) - CDate(dFrom)) + 1
        If days < 1 Then days = 1
        CalcTotalMinutes = days * M_Settings.GetLong("leave.work_minutes_per_day", 465)
    End If
End Function

'------------------------------------------------------------------------------
' 関数: ParseDate / ParseTime
' 機能 : 文字列から Date を解析。失敗時 Empty
'------------------------------------------------------------------------------
Private Function ParseDate(ByVal s As String) As Variant
    If Len(Trim$(s)) = 0 Then Exit Function
    On Error Resume Next
    ParseDate = CDate(s)
    On Error GoTo 0
End Function

Private Function ParseTime(ByVal s As String) As Variant
    If Len(Trim$(s)) = 0 Then Exit Function
    On Error Resume Next
    ParseTime = CDate(s)
    On Error GoTo 0
End Function

'------------------------------------------------------------------------------
' イベント: btnDraft_Click
' 機能    : 下書き保存（status=draft で M_Application.Save）
'------------------------------------------------------------------------------
Private Sub btnDraft_Click()
    On Error GoTo Failed
    Dim app As C_Application
    Set app = BuildApplication()
    If app Is Nothing Then Exit Sub

    Dim errMsg As String
    errMsg = ValidateApplication(app)
    If Len(errMsg) > 0 Then
        MsgBox errMsg, vbExclamation
        Exit Sub
    End If

    app.Status = "draft"
    M_Application.Save app
    m_resultId = app.Id
    m_isDirty = False
    MsgBox "下書きを保存しました", vbInformation
    Me.Hide
    Exit Sub
Failed:
    MsgBox "下書き保存に失敗しました: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' イベント: btnSubmit_Click
' 機能    : 提出（draft 保存 → M_Workflow.Submit）
'------------------------------------------------------------------------------
Private Sub btnSubmit_Click()
    On Error GoTo Failed
    Dim app As C_Application
    Set app = BuildApplication()
    If app Is Nothing Then Exit Sub

    Dim errMsg As String
    errMsg = ValidateApplication(app)
    If Len(errMsg) > 0 Then
        MsgBox errMsg, vbExclamation
        Exit Sub
    End If

    app.Status = "draft"
    M_Application.Save app
    M_Workflow.Submit app.Id

    Dim saved As C_Application
    Set saved = M_Application.Load(app.Id)
    m_resultId = app.Id
    m_isDirty = False
    MsgBox "申請を提出しました。申請番号: " & _
           IIf(saved Is Nothing, "(採番失敗)", saved.ApplicationNumber), vbInformation
    Me.Hide
    Exit Sub
Failed:
    MsgBox "提出に失敗しました: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' イベント: btnCancel_Click
' 機能    : 編集中なら確認後にフォームを閉じる
'------------------------------------------------------------------------------
Private Sub btnCancel_Click()
    If m_isDirty Then
        If MsgBox("入力中の内容は破棄されます。よろしいですか？", _
                  vbYesNo + vbQuestion) <> vbYes Then Exit Sub
    End If
    m_resultId = ""
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' イベント: UserForm_QueryClose
' 機能    : × ボタンでもキャンセル相当
'------------------------------------------------------------------------------
Private Sub UserForm_QueryClose(Cancel As Integer, CloseMode As Integer)
    If m_isDirty And CloseMode = 0 Then
        If MsgBox("入力中の内容は破棄されます。よろしいですか？", _
                  vbYesNo + vbQuestion) <> vbYes Then
            Cancel = 1
            Exit Sub
        End If
    End If
    m_resultId = ""
End Sub

'------------------------------------------------------------------------------
' 関数: BuildApplication
' 機能 : フォーム入力から C_Application を構築する
'        編集モード時は既存値を引き継ぎ、新規時は新規生成
'------------------------------------------------------------------------------
Private Function BuildApplication() As C_Application
    Dim app As C_Application

    If m_mode = "edit" And Len(m_applicationId) > 0 Then
        Set app = M_Application.Load(m_applicationId)
        If app Is Nothing Then
            MsgBox "編集対象の申請が見つかりません", vbExclamation
            Exit Function
        End If
    Else
        Set app = New C_Application
        app.ApplicationType = "leave_annual_paid"
        app.LeaveType = "annual_paid_leave"
    End If

    Dim userId As String
    userId = GetSelectedApplicantUserId()
    app.ApplicantUserId = userId
    app.ApplicantDisplayName = M_Application.GetUserDisplayName(userId)

    app.TakeUnit = IIf(Me.optTakeHour.Value, "hour", "day")
    app.LeaveDateFrom = ParseDate(Me.txtDateFrom.Text)
    app.LeaveDateTo = ParseDate(Me.txtDateTo.Text)
    If app.TakeUnit = "hour" Then
        app.LeaveTimeFrom = ParseTime(Me.cboTimeFrom.Text)
        app.LeaveTimeTo = ParseTime(Me.cboTimeTo.Text)
    Else
        app.LeaveTimeFrom = Empty
        app.LeaveTimeTo = Empty
    End If

    Dim minutes As Long
    minutes = CalcTotalMinutes()
    app.TotalMinutes = minutes
    app.TotalDays = minutes / M_Settings.GetLong("leave.work_minutes_per_day", 465)

    app.Reason = Me.txtReason.Text
    app.Remarks = Me.txtRemarks.Text

    Set BuildApplication = app
End Function

'------------------------------------------------------------------------------
' 関数: ValidateApplication
' 機能 : 入力検証。問題があればエラーメッセージを返す（空文字なら OK）
'------------------------------------------------------------------------------
Private Function ValidateApplication(ByVal app As C_Application) As String
    If Len(app.ApplicantUserId) = 0 Then
        ValidateApplication = "申請者を選択してください"
        Exit Function
    End If
    If IsEmpty(app.LeaveDateFrom) Or IsEmpty(app.LeaveDateTo) Then
        ValidateApplication = "取得日を入力してください（yyyy/mm/dd 形式）"
        Exit Function
    End If
    If CDate(app.LeaveDateFrom) > CDate(app.LeaveDateTo) Then
        ValidateApplication = "取得開始日は終了日以前にしてください"
        Exit Function
    End If
    If app.TakeUnit = "hour" Then
        If CDate(app.LeaveDateFrom) <> CDate(app.LeaveDateTo) Then
            ValidateApplication = "時間取得は同日のみ可能です"
            Exit Function
        End If
        If IsEmpty(app.LeaveTimeFrom) Or IsEmpty(app.LeaveTimeTo) Then
            ValidateApplication = "取得時刻を入力してください"
            Exit Function
        End If
        If CDate(app.LeaveTimeFrom) >= CDate(app.LeaveTimeTo) Then
            ValidateApplication = "開始時刻は終了時刻より前にしてください"
            Exit Function
        End If
        If app.TotalMinutes Mod 15 <> 0 Then
            ValidateApplication = "取得時刻は15分単位で指定してください"
            Exit Function
        End If
    End If
End Function
