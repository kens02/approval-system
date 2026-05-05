Attribute VB_Name = "M_Export"
'==============================================================================
' モジュール: M_Export
' 概要      : Web 版インポート用の CSV エクスポート
'             import-spec.md §3-§5 に準拠
' 参照      : import-spec.md
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: ExportAll
' 機能       : 全テーブルを Web 版インポート可能な CSV 群として出力する
' 引数       : targetDir - 出力先ディレクトリ（既存）
' 備考       : 環境設定パスワード認証必須。1テナント分のIDを生成して全行に付与
'------------------------------------------------------------------------------
Public Sub ExportAll(ByVal targetDir As String)
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub
    If Len(Dir(targetDir, vbDirectory)) = 0 Then
        MsgBox "出力先ディレクトリが存在しません: " & targetDir, vbExclamation
        Exit Sub
    End If

    Dim sep As String                           ' パス区切り文字
    sep = Application.PathSeparator

    Application.ScreenUpdating = False
    Application.Calculation = xlCalculationManual
    On Error GoTo Cleanup

    Dim tenantId As String                      ' 全行に付与するテナントID
    tenantId = M_Util.NewGuid()

    ExportTenants targetDir & sep & "tenants.csv", tenantId
    ExportUsers targetDir & sep & "users.csv", tenantId
    ExportRoutes targetDir & sep & "approval_routes.csv", tenantId
    ExportRouteSteps targetDir & sep & "approval_route_steps.csv", tenantId
    ExportApplications targetDir & sep & "applications.csv", tenantId
    ExportLeaveDetails targetDir & sep & "leave_applications.csv", tenantId
    ExportLogs targetDir & sep & "approval_step_logs.csv", tenantId
    ExportBalances targetDir & sep & "leave_balances.csv", tenantId
    ExportTemplates targetDir & sep & "email_templates.csv", tenantId
    ExportSettings targetDir & sep & "system_settings.csv", tenantId
    WriteManifest targetDir & sep & "_manifest.json", tenantId

    MsgBox "エクスポート完了: " & targetDir, vbInformation

Cleanup:
    Dim errSaved As Long: errSaved = Err.Number
    Dim errMsg As String:  errMsg = Err.Description
    Application.Calculation = xlCalculationAutomatic
    Application.ScreenUpdating = True
    If errSaved <> 0 Then
        MsgBox "エクスポート失敗: " & errMsg, vbCritical
    End If
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportTenants
' 機能       : tenants.csv を出力する（1行のみ）
'------------------------------------------------------------------------------
Private Sub ExportTenants(ByVal filePath As String, ByVal tenantId As String)
    Dim fnum As Integer
    Dim now_ As String: now_ = M_Util.ToIso(Now)
    fnum = OpenForWrite(filePath)
    PrintLine fnum, M_Util.JoinCsv(Array("id", "name", "code", "is_active", _
                                          "created_at", "updated_at"))
    PrintLine fnum, M_Util.JoinCsv(Array(tenantId, _
        M_Settings.GetString("tenant.name", "Default"), _
        M_Settings.GetString("tenant.code", "default"), _
        "true", now_, now_))
    Close #fnum
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportUsers
' 機能       : users.csv を出力する（roles はビット和に変換）
'------------------------------------------------------------------------------
Private Sub ExportUsers(ByVal filePath As String, ByVal tenantId As String)
    Dim ws As Worksheet
    Set ws = ThisWorkbook.Worksheets("ユーザーマスタ")

    Dim fnum As Integer
    fnum = OpenForWrite(filePath)
    PrintLine fnum, M_Util.JoinCsv(Array("id", "tenant_id", "name_last", "name_first", _
        "display_name", "email", "department", "roles", "password_hash", _
        "is_active", "created_at", "updated_at"))

    Dim lastRow As Long, r As Long
    Dim now_ As String: now_ = M_Util.ToIso(Now)
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        Dim roleBits As Long                    ' Web版で使用するビット和
        roleBits = 0
        If M_Util.StrToBool(ws.Cells(r, 8).Value) Then roleBits = roleBits Or 15  ' actor
        If M_Util.StrToBool(ws.Cells(r, 9).Value) Then roleBits = roleBits Or 48  ' admin
        PrintLine fnum, M_Util.JoinCsv(Array( _
            M_Util.SafeCStr(ws.Cells(r, 1).Value), tenantId, _
            M_Util.SafeCStr(ws.Cells(r, 2).Value), _
            M_Util.SafeCStr(ws.Cells(r, 3).Value), _
            M_Util.SafeCStr(ws.Cells(r, 4).Value), _
            M_Util.SafeCStr(ws.Cells(r, 5).Value), _
            M_Util.SafeCStr(ws.Cells(r, 6).Value), _
            CStr(roleBits), "RESET_REQUIRED", _
            IIf(M_Util.StrToBool(ws.Cells(r, 10).Value), "true", "false"), _
            now_, now_))
    Next r
    Close #fnum
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportRoutes / ExportRouteSteps
' 機能       : 決裁ルート / ステップを出力
'------------------------------------------------------------------------------
Private Sub ExportRoutes(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "決裁ルート", _
        Array("id", "tenant_id", "name", "applicant_user_id", "is_active", "created_at", "updated_at"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5, 6)
End Sub

Private Sub ExportRouteSteps(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "決裁ルートステップ", _
        Array("id", "tenant_id", "route_id", "step_order", "step_type", "assignee_user_id"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5)
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportApplications
' 機能       : 申請リストを CSV 出力（is_deleted 行も含める）
'------------------------------------------------------------------------------
Private Sub ExportApplications(ByVal filePath As String, ByVal tenantId As String)
    Dim ws As Worksheet: Set ws = ThisWorkbook.Worksheets("申請リスト")
    Dim fnum As Integer
    fnum = OpenForWrite(filePath)
    PrintLine fnum, M_Util.JoinCsv(Array("id", "tenant_id", "application_number", _
        "applicant_user_id", "application_type", "status", "current_step_order", _
        "parent_application_id", "is_deleted", "submitted_at", "decided_at", _
        "closed_at", "closed_by_user_id", "created_at", "updated_at"))

    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        PrintLine fnum, M_Util.JoinCsv(Array( _
            M_Util.SafeCStr(ws.Cells(r, 1).Value), tenantId, _
            M_Util.SafeCStr(ws.Cells(r, 2).Value), _
            M_Util.SafeCStr(ws.Cells(r, 3).Value), _
            M_Util.SafeCStr(ws.Cells(r, 5).Value), _
            M_Util.SafeCStr(ws.Cells(r, 6).Value), _
            M_Util.SafeCStr(ws.Cells(r, 7).Value), _
            M_Util.SafeCStr(ws.Cells(r, 8).Value), _
            LCase$(M_Util.BoolToStr(ws.Cells(r, 9).Value)), _
            M_Util.ToIso(ws.Cells(r, 10).Value), _
            M_Util.ToIso(ws.Cells(r, 11).Value), _
            M_Util.ToIso(ws.Cells(r, 12).Value), _
            M_Util.SafeCStr(ws.Cells(r, 13).Value), _
            M_Util.ToIso(ws.Cells(r, 14).Value), _
            M_Util.ToIso(ws.Cells(r, 15).Value)))
    Next r
    Close #fnum
End Sub

Private Sub ExportLeaveDetails(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "休暇詳細", _
        Array("id", "tenant_id", "application_id", "leave_type", "take_unit", _
              "date_from", "date_to", "time_from", "time_to", _
              "total_minutes", "total_days", "reason", "remarks"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12)
End Sub

Private Sub ExportLogs(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "操作ログ", _
        Array("id", "tenant_id", "application_id", "step_order", "step_type", _
              "assignee_user_id", "action", "is_proxy", "action_at", "comment", "is_completed"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5, 7, 8, 9, 10, -2)  ' 最後のis_completedは固定TRUE扱い
End Sub

Private Sub ExportBalances(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "休暇残管理", _
        Array("id", "tenant_id", "user_id", "balance_year", "balance_month", _
              "carry_over_days", "granted_days", "used_minutes"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5, 6, 7)
End Sub

Private Sub ExportTemplates(ByVal filePath As String, ByVal tenantId As String)
    DumpSheetCsv filePath, "メールテンプレート", _
        Array("id", "tenant_id", "event_type", "subject_template", "body_template", "is_html"), _
        tenantId, _
        Array(1, -1, 2, 3, 4, 5)
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ExportSettings
' 機能       : system_settings.csv を出力（環境設定シートから必要キーのみ抽出）
'------------------------------------------------------------------------------
Private Sub ExportSettings(ByVal filePath As String, ByVal tenantId As String)
    Dim fnum As Integer
    fnum = OpenForWrite(filePath)
    PrintLine fnum, M_Util.JoinCsv(Array("tenant_id", "monthly_grant_days", _
        "max_carryover_days", "work_minutes_per_day", "fiscal_year_start_month"))
    PrintLine fnum, M_Util.JoinCsv(Array(tenantId, _
        CStr(M_Settings.GetDouble("leave.monthly_grant_days", 2#)), _
        CStr(M_Settings.GetDouble("leave.max_carryover_days", 30#)), _
        CStr(M_Settings.GetLong("leave.work_minutes_per_day", 465)), _
        CStr(M_Settings.GetLong("leave.fiscal_year_start_month", 4))))
    Close #fnum
End Sub

'------------------------------------------------------------------------------
' プロシージャ: WriteManifest
' 機能       : エクスポートのメタ情報 _manifest.json を出力する
'------------------------------------------------------------------------------
Private Sub WriteManifest(ByVal filePath As String, ByVal tenantId As String)
    Dim fnum As Integer
    fnum = OpenForWrite(filePath)
    Print #fnum, "{"
    Print #fnum, "  ""exported_at"": """ & M_Util.ToIso(Now) & ""","
    Print #fnum, "  ""source_file"": """ & Replace(ThisWorkbook.FullName, "\", "\\") & ""","
    Print #fnum, "  ""exporter_version"": ""1.0"","
    Print #fnum, "  ""tenant"": {"
    Print #fnum, "    ""id"": """ & tenantId & ""","
    Print #fnum, "    ""name"": """ & M_Settings.GetString("tenant.name", "Default") & ""","
    Print #fnum, "    ""code"": """ & M_Settings.GetString("tenant.code", "default") & """"
    Print #fnum, "  }"
    Print #fnum, "}"
    Close #fnum
End Sub

'------------------------------------------------------------------------------
' プロシージャ: DumpSheetCsv
' 機能       : 汎用シートダンプ（ヘッダ＋本体行を CSV に出力）
' 引数       : filePath, sheetName, headerArr, tenantId, colMap
'              colMap[i] が -1 なら tenantId、-2 なら "true" を埋める
'------------------------------------------------------------------------------
Private Sub DumpSheetCsv(ByVal filePath As String, ByVal sheetName As String, _
                          ByRef headerArr As Variant, ByVal tenantId As String, _
                          ByRef colMap As Variant)
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets(sheetName)
    On Error GoTo 0

    Dim fnum As Integer
    fnum = OpenForWrite(filePath)
    PrintLine fnum, M_Util.JoinCsv(headerArr)
    If ws Is Nothing Then
        Close #fnum
        Exit Sub
    End If

    Dim lastRow As Long, r As Long, i As Long
    lastRow = ws.Cells(ws.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        Dim values() As Variant
        ReDim values(LBound(colMap) To UBound(colMap))
        For i = LBound(colMap) To UBound(colMap)
            Select Case CLng(colMap(i))
                Case -1: values(i) = tenantId
                Case -2: values(i) = "true"
                Case Else
                    Dim v As Variant
                    v = ws.Cells(r, CLng(colMap(i))).Value
                    If VarType(v) = vbDate Then
                        values(i) = M_Util.ToIso(v)
                    ElseIf VarType(v) = vbBoolean Then
                        values(i) = LCase$(M_Util.BoolToStr(v))
                    Else
                        values(i) = M_Util.SafeCStr(v)
                    End If
            End Select
        Next i
        PrintLine fnum, M_Util.JoinCsv(values)
    Next r
    Close #fnum
End Sub

'------------------------------------------------------------------------------
' 関数: OpenForWrite
' 機能 : UTF-8 BOM 付きでファイルを書込モードで開く（FileNumber を返す）
'------------------------------------------------------------------------------
Private Function OpenForWrite(ByVal filePath As String) As Integer
    Dim fnum As Integer
    fnum = FreeFile
    Open filePath For Output As #fnum
    OpenForWrite = fnum
End Function

'------------------------------------------------------------------------------
' プロシージャ: PrintLine
' 機能 : 1行 LF で書き出す（CRLF を避けるため Print 経由）
'------------------------------------------------------------------------------
Private Sub PrintLine(ByVal fnum As Integer, ByVal s As String)
    Print #fnum, s
End Sub
