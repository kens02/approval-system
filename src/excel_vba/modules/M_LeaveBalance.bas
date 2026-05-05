Attribute VB_Name = "M_LeaveBalance"
'==============================================================================
' モジュール: M_LeaveBalance
' 概要      : 休暇残日数の計算（永続化はせず都度算出）
'             月次付与・年度繰越バッチも提供
' 参照      : data-model.md §5, basic-design.md §5.2
'==============================================================================
Option Explicit

' --- 休暇残管理シート列番号 ---
Private Const LB_COL_ID As Long = 1
Private Const LB_COL_USER_ID As Long = 2
Private Const LB_COL_YEAR As Long = 3
Private Const LB_COL_MONTH As Long = 4
Private Const LB_COL_CARRY_OVER As Long = 5
Private Const LB_COL_GRANTED As Long = 6
Private Const LB_COL_USED_MIN As Long = 7

'------------------------------------------------------------------------------
' 関数: GetRemaining
' 機能 : 指定ユーザーの「指定日時点」での休暇残日数を計算する
' 引数 : userId  - 対象ユーザーID
'        asOf    - 基準日（省略時は今日）
' 戻値 : Double  残日数（小数）
' 計算 : remaining = carry_over_days(年度開始月)
'                   + Σ granted_days(年度開始月から asOf 月まで)
'                   - Σ used_minutes(該当年度内) / work_minutes_per_day
'------------------------------------------------------------------------------
Public Function GetRemaining(ByVal userId As String, _
                              Optional ByVal asOf As Variant) As Double
    If IsMissing(asOf) Then asOf = Date

    Dim fyStartMonth As Long                    ' 年度開始月（既定 4）
    Dim workMinPerDay As Long                   ' 1日労働分数（既定 465）
    Dim fyStart As Date                         ' 年度開始日
    Dim carried As Double                       ' 繰越日数
    Dim granted As Double                       ' 当年度付与累計
    Dim usedDays As Double                      ' 当年度取得済（日換算）

    fyStartMonth = M_Settings.GetLong("leave.fiscal_year_start_month", 4)
    workMinPerDay = M_Settings.GetLong("leave.work_minutes_per_day", 465)
    fyStart = FiscalYearStart(CDate(asOf), fyStartMonth)

    carried = GetCarryOver(userId, Year(fyStart), fyStartMonth)
    granted = SumGranted(userId, fyStart, CDate(asOf))
    usedDays = SumUsedMinutes(userId, fyStart, CDate(asOf)) / workMinPerDay

    GetRemaining = (carried + granted) - usedDays
End Function

'------------------------------------------------------------------------------
' 関数: FiscalYearStart
' 機能 : 指定日時点の年度開始日を返す
'------------------------------------------------------------------------------
Public Function FiscalYearStart(ByVal d As Date, ByVal startMonth As Long) As Date
    Dim y As Long
    y = Year(d)
    If Month(d) < startMonth Then y = y - 1
    FiscalYearStart = DateSerial(y, startMonth, 1)
End Function

'------------------------------------------------------------------------------
' 関数: GetCarryOver
' 機能 : 指定年・指定月の繰越日数を取得する（年度開始月の行のみ意味を持つ）
'------------------------------------------------------------------------------
Private Function GetCarryOver(ByVal userId As String, ByVal year As Long, _
                               ByVal startMonth As Long) As Double
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("休暇残管理")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, LB_COL_ID).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, LB_COL_USER_ID).Value), userId, vbTextCompare) = 0 _
           And CLng(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_YEAR).Value))) = year _
           And CLng(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_MONTH).Value))) = startMonth Then
            GetCarryOver = CDbl(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_CARRY_OVER).Value)))
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' 関数: SumGranted
' 機能 : 指定ユーザーの年度開始から asOf までの granted_days 合計を返す
'------------------------------------------------------------------------------
Private Function SumGranted(ByVal userId As String, ByVal fyStart As Date, _
                             ByVal asOf As Date) As Double
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("休暇残管理")
    On Error GoTo 0
    If ws Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long
    Dim total As Double                         ' 合計値
    Dim ym As Date                              ' 行の年月（日付化）
    lastRow = ws.Cells(ws.Rows.Count, LB_COL_ID).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, LB_COL_USER_ID).Value), userId, vbTextCompare) = 0 Then
            ym = DateSerial(CLng(Val(ws.Cells(r, LB_COL_YEAR).Value)), _
                            CLng(Val(ws.Cells(r, LB_COL_MONTH).Value)), 1)
            If ym >= fyStart And ym <= asOf Then
                total = total + CDbl(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_GRANTED).Value)))
            End If
        End If
    Next r
    SumGranted = total
End Function

'------------------------------------------------------------------------------
' 関数: SumUsedMinutes
' 機能 : 指定ユーザーが当年度に承認済み/決裁済み/完了で取得した分数を合計
'        （差し戻し・取り消しは除外）
'------------------------------------------------------------------------------
Private Function SumUsedMinutes(ByVal userId As String, ByVal fyStart As Date, _
                                  ByVal asOf As Date) As Long
    Dim wsApp As Worksheet                      ' 申請リスト
    Dim wsLeave As Worksheet                    ' 休暇詳細
    On Error Resume Next
    Set wsApp = ThisWorkbook.Worksheets("申請リスト")
    Set wsLeave = ThisWorkbook.Worksheets("休暇詳細")
    On Error GoTo 0
    If wsApp Is Nothing Or wsLeave Is Nothing Then Exit Function

    Dim lastRow As Long, r As Long
    Dim status As String                        ' 申請ステータス
    Dim isDeleted As Boolean                    ' ソフトデリート判定
    Dim appId As String
    Dim leaveRow As Long
    Dim dateFrom As Variant
    Dim total As Long                           ' 合計分数

    lastRow = wsApp.Cells(wsApp.Rows.Count, 1).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(wsApp.Cells(r, 3).Value), userId, vbTextCompare) = 0 Then
            status = M_Util.SafeCStr(wsApp.Cells(r, 6).Value)
            isDeleted = M_Util.StrToBool(wsApp.Cells(r, 9).Value)
            ' 取得済とみなす状態
            If Not isDeleted And (status = "decided" Or status = "closed") Then
                appId = M_Util.SafeCStr(wsApp.Cells(r, 1).Value)
                leaveRow = M_Sheet.FindRowByValue(wsLeave, 2, appId)
                If leaveRow > 0 Then
                    dateFrom = M_Util.SafeCDate(wsLeave.Cells(leaveRow, 5).Value)
                    If Not IsEmpty(dateFrom) Then
                        If CDate(dateFrom) >= fyStart And CDate(dateFrom) <= asOf Then
                            total = total + CLng(Val(M_Util.SafeCStr(wsLeave.Cells(leaveRow, 9).Value)))
                        End If
                    End If
                End If
            End If
        End If
    Next r
    SumUsedMinutes = total
End Function

'------------------------------------------------------------------------------
' プロシージャ: RunMonthlyGrantBatch
' 機能       : 月次付与バッチ。当月行が無いユーザーに付与日数を追加する
' 備考       : 環境設定者のみ実行可
'------------------------------------------------------------------------------
Public Sub RunMonthlyGrantBatch()
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub

    Dim wsUsers As Worksheet
    Dim wsBalance As Worksheet
    Set wsUsers = ThisWorkbook.Worksheets("ユーザーマスタ")
    Set wsBalance = ThisWorkbook.Worksheets("休暇残管理")

    Dim grantDays As Double
    grantDays = M_Settings.GetDouble("leave.monthly_grant_days", 2#)

    Dim y As Long: y = Year(Date)
    Dim m As Long: m = Month(Date)
    Dim lastRow As Long, r As Long
    lastRow = wsUsers.Cells(wsUsers.Rows.Count, 1).End(xlUp).Row
    Dim added As Long                           ' 追加件数

    For r = 2 To lastRow
        If M_Util.StrToBool(wsUsers.Cells(r, 10).Value) Then  ' is_active
            Dim uid As String
            uid = M_Util.SafeCStr(wsUsers.Cells(r, 1).Value)
            If Not HasBalanceRow(wsBalance, uid, y, m) Then
                AppendBalanceRow wsBalance, uid, y, m, 0#, grantDays, 0
                added = added + 1
            End If
        End If
    Next r
    MsgBox "月次付与バッチ完了: " & added & " 件追加しました", vbInformation
End Sub

'------------------------------------------------------------------------------
' プロシージャ: RunFiscalYearCarryOverBatch
' 機能       : 年度繰越バッチ。残日数を上限内で繰越して新年度の行を追加
'------------------------------------------------------------------------------
Public Sub RunFiscalYearCarryOverBatch()
    If Not M_Auth.RequireAuth(AuthLevel_Admin) Then Exit Sub

    Dim wsUsers As Worksheet
    Dim wsBalance As Worksheet
    Set wsUsers = ThisWorkbook.Worksheets("ユーザーマスタ")
    Set wsBalance = ThisWorkbook.Worksheets("休暇残管理")

    Dim startMonth As Long
    Dim maxCarry As Double
    startMonth = M_Settings.GetLong("leave.fiscal_year_start_month", 4)
    maxCarry = M_Settings.GetDouble("leave.max_carryover_days", 30#)

    Dim newY As Long
    newY = Year(Date)
    If Month(Date) < startMonth Then newY = Year(Date)  ' 年度開始月以前なら今年度開始

    Dim lastRow As Long, r As Long
    lastRow = wsUsers.Cells(wsUsers.Rows.Count, 1).End(xlUp).Row

    For r = 2 To lastRow
        If M_Util.StrToBool(wsUsers.Cells(r, 10).Value) Then
            Dim uid As String
            uid = M_Util.SafeCStr(wsUsers.Cells(r, 1).Value)
            Dim asOfPrev As Date                ' 前年度末
            asOfPrev = DateSerial(newY, startMonth, 1) - 1
            Dim remaining As Double
            remaining = GetRemaining(uid, asOfPrev)
            If remaining < 0 Then remaining = 0
            If remaining > maxCarry Then remaining = maxCarry
            If Not HasBalanceRow(wsBalance, uid, newY, startMonth) Then
                AppendBalanceRow wsBalance, uid, newY, startMonth, remaining, 0#, 0
            End If
        End If
    Next r
    MsgBox "年度繰越バッチ完了", vbInformation
End Sub

'------------------------------------------------------------------------------
' 関数: HasBalanceRow
' 機能 : 指定ユーザー・年・月の残管理行が存在するか判定
'------------------------------------------------------------------------------
Private Function HasBalanceRow(ByVal ws As Worksheet, ByVal userId As String, _
                                ByVal year As Long, ByVal month As Long) As Boolean
    Dim lastRow As Long, r As Long
    lastRow = ws.Cells(ws.Rows.Count, LB_COL_ID).End(xlUp).Row
    For r = 2 To lastRow
        If StrComp(M_Util.SafeCStr(ws.Cells(r, LB_COL_USER_ID).Value), userId, vbTextCompare) = 0 _
           And CLng(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_YEAR).Value))) = year _
           And CLng(Val(M_Util.SafeCStr(ws.Cells(r, LB_COL_MONTH).Value))) = month Then
            HasBalanceRow = True
            Exit Function
        End If
    Next r
End Function

'------------------------------------------------------------------------------
' プロシージャ: AppendBalanceRow
' 機能       : 残管理シートに1行追加する
'------------------------------------------------------------------------------
Private Sub AppendBalanceRow(ByVal ws As Worksheet, ByVal userId As String, _
                              ByVal year As Long, ByVal month As Long, _
                              ByVal carryOver As Double, ByVal granted As Double, _
                              ByVal usedMin As Long)
    Dim row(0 To 6) As Variant
    row(0) = M_Util.NewGuid()
    row(1) = userId
    row(2) = year
    row(3) = month
    row(4) = carryOver
    row(5) = granted
    row(6) = usedMin
    M_Sheet.AppendRow ws, row
End Sub
