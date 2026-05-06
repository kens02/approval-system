Attribute VB_Name = "M_Main"
'==============================================================================
' モジュール: M_Main
' 概要      : 各シートに配置するボタンのエントリポイント群
'             業務ロジックは M_Workflow / M_Application 等へ委譲
'==============================================================================
Option Explicit

' --- 申請リストシート上での選択行から application_id を取り出す列番号 ---
Private Const APP_LIST_ID_COL As Long = 1

'------------------------------------------------------------------------------
' プロシージャ: SubmitFromForm
' 機能       : 定型用紙シートの入力内容から申請を作成し、提出まで実行する
' 備考       : 「提出する」ボタンに割り当て
'------------------------------------------------------------------------------
Public Sub SubmitFromForm()
    On Error GoTo Failed

    Dim ws As Worksheet                         ' 定型用紙
    Set ws = ThisWorkbook.Worksheets("定型用紙")

    Dim app As C_Application                    ' 新規申請
    Set app = New C_Application
    PopulateFromForm ws, app

    ' バリデーション
    Dim errMsg As String
    errMsg = ValidateLeave(app)
    If Len(errMsg) > 0 Then
        MsgBox errMsg, vbExclamation
        Exit Sub
    End If

    app.Status = "draft"
    app.ApplicationType = "leave_annual_paid"
    app.LeaveType = "annual_paid_leave"

    M_Application.Save app
    M_Workflow.Submit app.Id

    MsgBox "申請を提出しました。申請番号: " & _
           Nz(M_Application.Load(app.Id).ApplicationNumber, "(採番失敗)"), _
           vbInformation
    Exit Sub
Failed:
    M_Logger.LogError "SubmitFromForm", Err.Number, Err.Description
    MsgBox "提出に失敗しました: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' プロシージャ: SaveDraft
' 機能       : 定型用紙の内容を draft として保存する（提出はしない）
'------------------------------------------------------------------------------
Public Sub SaveDraft()
    On Error GoTo Failed

    Dim ws As Worksheet
    Set ws = ThisWorkbook.Worksheets("定型用紙")

    Dim app As C_Application
    Set app = New C_Application
    PopulateFromForm ws, app
    app.Status = "draft"
    app.ApplicationType = "leave_annual_paid"
    app.LeaveType = "annual_paid_leave"

    M_Application.Save app
    MsgBox "下書きを保存しました", vbInformation
    Exit Sub
Failed:
    MsgBox "下書き保存に失敗: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ApproveSelected
' 機能       : 申請リストで選択中の行を承認する
'------------------------------------------------------------------------------
Public Sub ApproveSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub

    Dim comment As String
    comment = ShowDecisionDialog("承認", appId)
    If StrComp(comment, "__CANCEL__", vbBinaryCompare) = 0 Then Exit Sub
    M_Workflow.Approve appId, comment
End Sub

'------------------------------------------------------------------------------
' プロシージャ: RejectSelected
' 機能       : 申請リストで選択中の行を差し戻す
'------------------------------------------------------------------------------
Public Sub RejectSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub

    Dim comment As String
    comment = ShowDecisionDialog("差し戻し", appId)
    If StrComp(comment, "__CANCEL__", vbBinaryCompare) = 0 Then Exit Sub
    M_Workflow.Reject appId, comment
End Sub

'------------------------------------------------------------------------------
' プロシージャ: DecideSelected
' 機能       : 申請リストで選択中の行を決裁する
'------------------------------------------------------------------------------
Public Sub DecideSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub
    M_Workflow.Decide appId, ""
End Sub

'------------------------------------------------------------------------------
' プロシージャ: CancelSelected
' 機能       : 申請リストで選択中の行を取り消す
'------------------------------------------------------------------------------
Public Sub CancelSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub
    If MsgBox("選択した申請を取り消しますか？", vbQuestion + vbYesNo) <> vbYes Then Exit Sub
    M_Workflow.Cancel appId
End Sub

'------------------------------------------------------------------------------
' プロシージャ: CloseSelected
' 機能       : 申請リストで選択中の行をクローズする（環境設定者のみ）
'------------------------------------------------------------------------------
Public Sub CloseSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub
    M_Workflow.Close_ appId
End Sub

'------------------------------------------------------------------------------
' プロシージャ: PrintSelected
' 機能       : 申請リストで選択中の行を定型用紙で印刷する
'------------------------------------------------------------------------------
Public Sub PrintSelected()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub
    M_Print.PrintForm appId
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportCsv
' 機能       : Web 版インポート用 CSV を出力する
'------------------------------------------------------------------------------
Public Sub ExportCsv()
    Dim folder As String                        ' 出力先フォルダ
    folder = SelectFolder("出力先フォルダを選択してください")
    If Len(folder) = 0 Then Exit Sub
    M_Export.ExportAll folder
End Sub

'------------------------------------------------------------------------------
' プロシージャ: OpenApplicationCardNew
' 機能       : 新規入力モードで F_ApplicationCard を開く
' 備考       : 「カード入力で新規作成」ボタンに割り当て
'------------------------------------------------------------------------------
Public Sub OpenApplicationCardNew()
    Dim f As Object
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_ApplicationCard")
    Dim newId As String
    newId = f.ShowNew()
    Unload f
    If Len(newId) > 0 Then
        ' 申請リストを更新したい場合はここで再描画処理を呼ぶ
    End If
    Exit Sub
Fallback:
    MsgBox "カード入力フォーム（F_ApplicationCard）が読み込まれていません。" & vbCrLf & _
           "VBE で UserForm をインポートしてください。", vbInformation
End Sub

'------------------------------------------------------------------------------
' プロシージャ: OpenApplicationCardEdit
' 機能       : 申請リストで選択中の draft / rejected 申請を編集モードで開く
'------------------------------------------------------------------------------
Public Sub OpenApplicationCardEdit()
    Dim appId As String
    appId = GetSelectedAppId()
    If Len(appId) = 0 Then Exit Sub

    Dim app As C_Application
    Set app = M_Application.Load(appId)
    If app Is Nothing Then
        MsgBox "申請が見つかりません", vbExclamation
        Exit Sub
    End If
    If app.Status <> "draft" And app.Status <> "rejected" Then
        MsgBox "編集できるのは下書き／差し戻し中の申請のみです", vbExclamation
        Exit Sub
    End If

    Dim f As Object
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_ApplicationCard")
    f.ShowEdit appId
    Unload f
    Exit Sub
Fallback:
    MsgBox "カード入力フォーム（F_ApplicationCard）が読み込まれていません。" & vbCrLf & _
           "VBE で UserForm をインポートしてください。", vbInformation
End Sub

'------------------------------------------------------------------------------
' プロシージャ: OpenAdminMenu
' 機能       : 環境設定者メニューを開く（環境設定パスワード認証必須）
'------------------------------------------------------------------------------
Public Sub OpenAdminMenu()
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub
    Dim f As Object
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_AdminMenu")
    f.Show vbModal
    Unload f
    Exit Sub
Fallback:
    MsgBox "環境設定メニュー（F_AdminMenu）が読み込まれていません。" & vbCrLf & _
           "VBE で UserForm をインポートしてください。", vbInformation
End Sub

'------------------------------------------------------------------------------
' 関数: GetSelectedAppId
' 機能 : 申請リストの選択中行から application_id を取得する
' 戻値 : 取得できなければ空文字列
'------------------------------------------------------------------------------
Private Function GetSelectedAppId() As String
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("申請リスト")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    If ActiveSheet.Name <> ws.Name Then
        MsgBox "申請リストシートで対象行を選択してください", vbExclamation
        Exit Function
    End If

    Dim r As Long
    r = ActiveCell.Row
    If r < 2 Then
        MsgBox "ヘッダ行ではなくデータ行を選択してください", vbExclamation
        Exit Function
    End If
    GetSelectedAppId = M_Util.SafeCStr(ws.Cells(r, APP_LIST_ID_COL).Value)
End Function

'------------------------------------------------------------------------------
' 関数: ShowDecisionDialog
' 機能 : 承認/差戻ダイアログを開いてコメントを取得する
' 戻値 : コメント文字列（キャンセル時は "__CANCEL__"）
'------------------------------------------------------------------------------
Private Function ShowDecisionDialog(ByVal action As String, ByVal appId As String) As String
    Dim f As Object
    On Error GoTo Fallback
    Set f = VBA.UserForms.Add("F_DecisionDialog")
    ShowDecisionDialog = f.Prompt(action, appId)
    Unload f
    Exit Function
Fallback:
    Dim s As String
    s = InputBox(action & "のコメントを入力してください（差し戻し時は必須）", action)
    If StrPtr(s) = 0 Then
        ShowDecisionDialog = "__CANCEL__"
    Else
        ShowDecisionDialog = s
    End If
End Function

'------------------------------------------------------------------------------
' プロシージャ: PopulateFromForm
' 機能       : 定型用紙シートの入力内容を C_Application に反映する
'------------------------------------------------------------------------------
Private Sub PopulateFromForm(ByVal ws As Worksheet, ByVal app As C_Application)
    app.ApplicantUserId = M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName())
    app.ApplicantDisplayName = M_Util.SafeCStr(ws.Range("C4").Value)
    app.TakeUnit = IIf(InStr(M_Util.SafeCStr(ws.Range("C7").Value), "時間") > 0, "hour", "day")
    app.LeaveDateFrom = M_Util.SafeCDate(ws.Range("C8").Value)
    app.LeaveDateTo = M_Util.SafeCDate(ws.Range("F8").Value)
    app.LeaveTimeFrom = ws.Range("C9").Value
    app.LeaveTimeTo = ws.Range("F9").Value

    ' 取得分数の自動計算
    Dim minutes As Long                         ' 合計分数
    Dim workMinPerDay As Long                   ' 1日労働分数（環境設定）
    workMinPerDay = M_Settings.GetLong("leave.work_minutes_per_day", 465)
    If app.TakeUnit = "hour" Then
        If IsDate(app.LeaveTimeFrom) And IsDate(app.LeaveTimeTo) Then
            minutes = CLng((CDate(app.LeaveTimeTo) - CDate(app.LeaveTimeFrom)) * 24 * 60)
        End If
    Else
        Dim days As Long
        If Not IsEmpty(app.LeaveDateFrom) And Not IsEmpty(app.LeaveDateTo) Then
            days = CLng(CDate(app.LeaveDateTo) - CDate(app.LeaveDateFrom)) + 1
            If days < 1 Then days = 1
            minutes = days * workMinPerDay
        End If
    End If
    app.TotalMinutes = minutes
    app.TotalDays = minutes / workMinPerDay

    app.Reason = M_Util.SafeCStr(ws.Range("C12").Value)
    app.Remarks = M_Util.SafeCStr(ws.Range("C13").Value)
End Sub

'------------------------------------------------------------------------------
' 関数: ValidateLeave
' 機能 : 休暇申請の入力内容を検証する。問題があればエラーメッセージを返す
'------------------------------------------------------------------------------
Private Function ValidateLeave(ByVal app As C_Application) As String
    If Len(app.ApplicantUserId) = 0 Then
        ValidateLeave = "申請者が解決できません。ユーザーマスタを確認してください。"
        Exit Function
    End If
    If IsEmpty(app.LeaveDateFrom) Or IsEmpty(app.LeaveDateTo) Then
        ValidateLeave = "取得日を入力してください"
        Exit Function
    End If
    If CDate(app.LeaveDateFrom) > CDate(app.LeaveDateTo) Then
        ValidateLeave = "取得開始日は終了日以前にしてください"
        Exit Function
    End If
    If app.TakeUnit = "hour" Then
        If CDate(app.LeaveDateFrom) <> CDate(app.LeaveDateTo) Then
            ValidateLeave = "時間取得は同日のみ可能です"
            Exit Function
        End If
        If Not IsDate(app.LeaveTimeFrom) Or Not IsDate(app.LeaveTimeTo) Then
            ValidateLeave = "取得時刻を入力してください"
            Exit Function
        End If
        If CDate(app.LeaveTimeFrom) >= CDate(app.LeaveTimeTo) Then
            ValidateLeave = "取得開始時刻は終了時刻より前にしてください"
            Exit Function
        End If
        If app.TotalMinutes Mod 15 <> 0 Then
            ValidateLeave = "取得時刻は15分単位で指定してください"
            Exit Function
        End If
    End If
End Function

'------------------------------------------------------------------------------
' 関数: SelectFolder
' 機能 : フォルダ選択ダイアログを表示する（FileDialog xlFolderPicker）
'------------------------------------------------------------------------------
Private Function SelectFolder(ByVal title As String) As String
    Dim fd As FileDialog
    Set fd = Application.FileDialog(msoFileDialogFolderPicker)
    fd.title = title
    If fd.Show <> -1 Then Exit Function
    SelectFolder = fd.SelectedItems(1)
End Function

'------------------------------------------------------------------------------
' 関数: Nz
' 機能 : 文字列が空なら代替値を返す（VBA 標準には無いため自前定義）
'------------------------------------------------------------------------------
Private Function Nz(ByVal v As Variant, ByVal alt As String) As String
    If IsNull(v) Or IsEmpty(v) Then
        Nz = alt
    ElseIf VarType(v) = vbString Then
        If Len(CStr(v)) = 0 Then Nz = alt Else Nz = CStr(v)
    Else
        Nz = CStr(v)
    End If
End Function
