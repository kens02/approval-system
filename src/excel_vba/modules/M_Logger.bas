Attribute VB_Name = "M_Logger"
'==============================================================================
' モジュール: M_Logger
' 概要      : 操作ログ・メール送信ログ・エラーログの追記
'             改ざん検知用にハッシュチェーン（前行hash + 当行内容のSHA-256）を付与
' 参照      : data-model.md §3.9, access-control.md §9
'==============================================================================
Option Explicit

' --- 操作ログ列番号 ---
Private Const OP_COL_LOG_ID As Long = 1
Private Const OP_COL_APPLICATION_ID As Long = 2
Private Const OP_COL_STEP_ORDER As Long = 3
Private Const OP_COL_STEP_TYPE As Long = 4
Private Const OP_COL_ASSIGNEE_ID As Long = 5
Private Const OP_COL_ASSIGNEE_NAME As Long = 6
Private Const OP_COL_ACTION As Long = 7
Private Const OP_COL_IS_PROXY As Long = 8
Private Const OP_COL_ACTION_AT As Long = 9
Private Const OP_COL_COMMENT As Long = 10
Private Const OP_COL_HASH As Long = 11
Private Const OP_COL_IS_DEBUG As Long = 12

' --- メール送信ログ列番号 ---
Private Const ML_COL_LOG_ID As Long = 1
Private Const ML_COL_APPLICATION_ID As Long = 2
Private Const ML_COL_EVENT_TYPE As Long = 3
Private Const ML_COL_TO_EMAIL As Long = 4
Private Const ML_COL_SUBJECT As Long = 5
Private Const ML_COL_BODY_EXCERPT As Long = 6
Private Const ML_COL_SENT_AT As Long = 7
Private Const ML_COL_STATUS As Long = 8
Private Const ML_COL_ERROR_MESSAGE As Long = 9

'------------------------------------------------------------------------------
' プロシージャ: Append
' 機能       : 操作ログに1件追記する
' 引数       : applicationId, stepOrder, stepType, assigneeUserId, action,
'              isProxy, comment
' 備考       : ハッシュチェーンを自動計算。デバッグモード中は is_debug=TRUE
'------------------------------------------------------------------------------
Public Sub Append(ByVal applicationId As String, _
                  ByVal stepOrder As Long, _
                  ByVal stepType As String, _
                  ByVal assigneeUserId As String, _
                  ByVal action As String, _
                  ByVal isProxy As Boolean, _
                  ByVal comment As String)

    Dim ws As Worksheet                         ' 操作ログシート
    Dim assigneeName As String                  ' 表示用名（参照値）
    Dim logId As String                         ' 新規 GUID
    Dim actionAt As String                      ' 実行日時
    Dim prevHash As String                      ' 直前行のハッシュ
    Dim newHash As String                       ' 当行のハッシュ
    Dim isDebug As Boolean                      ' デバッグモード判定
    Dim row(0 To 11) As Variant                 ' 1行分の値

    Set ws = EnsureLogSheet("操作ログ")
    logId = M_Util.NewGuid()
    actionAt = M_Util.NowString()
    assigneeName = M_Application.GetUserDisplayName(assigneeUserId)
    prevHash = GetLastHash(ws)
    isDebug = SafeIsDebugMode()
    newHash = M_Util.HashPassword(prevHash & "|" & logId & "|" & applicationId & "|" & _
                                   action & "|" & actionAt & "|" & assigneeUserId, "log_chain_v1")

    row(OP_COL_LOG_ID - 1) = logId
    row(OP_COL_APPLICATION_ID - 1) = applicationId
    row(OP_COL_STEP_ORDER - 1) = stepOrder
    row(OP_COL_STEP_TYPE - 1) = stepType
    row(OP_COL_ASSIGNEE_ID - 1) = assigneeUserId
    row(OP_COL_ASSIGNEE_NAME - 1) = assigneeName
    row(OP_COL_ACTION - 1) = action
    row(OP_COL_IS_PROXY - 1) = M_Util.BoolToStr(isProxy)
    row(OP_COL_ACTION_AT - 1) = actionAt
    row(OP_COL_COMMENT - 1) = comment
    row(OP_COL_HASH - 1) = newHash
    row(OP_COL_IS_DEBUG - 1) = M_Util.BoolToStr(isDebug)

    M_Sheet.AppendRow ws, row
End Sub

'------------------------------------------------------------------------------
' プロシージャ: AppendMail
' 機能       : メール送信ログに1件追記する
' 引数       : applicationId, eventType, toEmail, subject, bodyExcerpt, status, errorMessage
'------------------------------------------------------------------------------
Public Sub AppendMail(ByVal applicationId As String, _
                      ByVal eventType As String, _
                      ByVal toEmail As String, _
                      ByVal subject As String, _
                      ByVal bodyExcerpt As String, _
                      ByVal status As String, _
                      ByVal errorMessage As String)

    Dim ws As Worksheet                         ' メール送信ログシート
    Dim row(0 To 8) As Variant                  ' 1行分の値

    Set ws = EnsureLogSheet("メール送信ログ")

    row(ML_COL_LOG_ID - 1) = M_Util.NewGuid()
    row(ML_COL_APPLICATION_ID - 1) = applicationId
    row(ML_COL_EVENT_TYPE - 1) = eventType
    row(ML_COL_TO_EMAIL - 1) = toEmail
    row(ML_COL_SUBJECT - 1) = subject
    row(ML_COL_BODY_EXCERPT - 1) = LeftN(bodyExcerpt, 500)
    row(ML_COL_SENT_AT - 1) = M_Util.NowString()
    row(ML_COL_STATUS - 1) = status
    row(ML_COL_ERROR_MESSAGE - 1) = errorMessage

    M_Sheet.AppendRow ws, row
End Sub

'------------------------------------------------------------------------------
' プロシージャ: AppendDebug
' 機能       : デバッグモード切替などの特殊操作を操作ログへ記録する
'------------------------------------------------------------------------------
Public Sub AppendDebug(ByVal eventName As String)
    Append "", -1, "decision", _
           M_Settings.LookupUserIdByLogin(M_Util.GetWindowsUserName()), _
           eventName, False, ""
End Sub

'------------------------------------------------------------------------------
' プロシージャ: LogError
' 機能       : エラーをデバッグログ的に記録する（イミディエイト + メールログ末尾）
'------------------------------------------------------------------------------
Public Sub LogError(ByVal procName As String, ByVal errNum As Long, ByVal errMsg As String)
    Debug.Print M_Util.NowString() & " [ERROR] " & procName & " (" & errNum & "): " & errMsg
    On Error Resume Next
    AppendMail "", "error", "", procName, errMsg, "failed", errMsg
End Sub

'------------------------------------------------------------------------------
' 関数: VerifyLogChain
' 機能 : 操作ログのハッシュチェーン整合性を検証する
' 戻値 : 整合していれば True、不整合があれば False
'------------------------------------------------------------------------------
Public Function VerifyLogChain() As Boolean
    Dim ws As Worksheet
    On Error Resume Next
    Set ws = ThisWorkbook.Worksheets("操作ログ")
    On Error GoTo 0
    If ws Is Nothing Then VerifyLogChain = True: Exit Function

    Dim lastRow As Long
    Dim r As Long
    Dim prevHash As String                      ' 累積ハッシュ
    Dim expectedHash As String                  ' 各行に対して再計算されるハッシュ
    Dim storedHash As String                    ' シートに保存されているハッシュ

    lastRow = ws.Cells(ws.Rows.Count, OP_COL_LOG_ID).End(xlUp).Row
    prevHash = ""
    For r = 2 To lastRow
        expectedHash = M_Util.HashPassword(prevHash & "|" & _
            M_Util.SafeCStr(ws.Cells(r, OP_COL_LOG_ID).Value) & "|" & _
            M_Util.SafeCStr(ws.Cells(r, OP_COL_APPLICATION_ID).Value) & "|" & _
            M_Util.SafeCStr(ws.Cells(r, OP_COL_ACTION).Value) & "|" & _
            M_Util.SafeCStr(ws.Cells(r, OP_COL_ACTION_AT).Value) & "|" & _
            M_Util.SafeCStr(ws.Cells(r, OP_COL_ASSIGNEE_ID).Value), "log_chain_v1")
        storedHash = M_Util.SafeCStr(ws.Cells(r, OP_COL_HASH).Value)
        If StrComp(expectedHash, storedHash, vbBinaryCompare) <> 0 Then
            VerifyLogChain = False
            Exit Function
        End If
        prevHash = storedHash
    Next r
    VerifyLogChain = True
End Function

'------------------------------------------------------------------------------
' 関数: GetLastHash
' 機能 : 操作ログ最終行のハッシュを取得する（チェーン継承用）
'------------------------------------------------------------------------------
Private Function GetLastHash(ByVal ws As Worksheet) As String
    Dim lastRow As Long
    lastRow = ws.Cells(ws.Rows.Count, OP_COL_LOG_ID).End(xlUp).Row
    If lastRow < 2 Then Exit Function
    GetLastHash = M_Util.SafeCStr(ws.Cells(lastRow, OP_COL_HASH).Value)
End Function

'------------------------------------------------------------------------------
' 関数: EnsureLogSheet
' 機能 : ログシートが無ければ作成して返す（ヘッダ行を初期化）
'------------------------------------------------------------------------------
Private Function EnsureLogSheet(ByVal sheetName As String) As Worksheet
    On Error Resume Next
    Set EnsureLogSheet = ThisWorkbook.Worksheets(sheetName)
    On Error GoTo 0
    If Not EnsureLogSheet Is Nothing Then Exit Function

    ' 無ければ作成
    Set EnsureLogSheet = ThisWorkbook.Worksheets.Add( _
        After:=ThisWorkbook.Worksheets(ThisWorkbook.Worksheets.Count))
    EnsureLogSheet.Name = sheetName

    Select Case sheetName
        Case "操作ログ"
            EnsureLogSheet.Range("A1:L1").Value = Array( _
                "log_id", "application_id", "step_order", "step_type", _
                "assignee_user_id", "assignee_display_name", "action", _
                "is_proxy", "action_at", "comment", "hash", "is_debug")
        Case "メール送信ログ"
            EnsureLogSheet.Range("A1:I1").Value = Array( _
                "log_id", "application_id", "event_type", "to_email", _
                "subject", "body_excerpt", "sent_at", "status", "error_message")
    End Select
End Function

'------------------------------------------------------------------------------
' 関数: LeftN
' 機能 : 文字列を先頭 n 文字で切り詰める（VBA 標準 Left の安全ラッパ）
'------------------------------------------------------------------------------
Private Function LeftN(ByVal s As String, ByVal n As Long) As String
    If Len(s) <= n Then
        LeftN = s
    Else
        LeftN = Left$(s, n)
    End If
End Function

'------------------------------------------------------------------------------
' 関数: SafeIsDebugMode
' 機能 : デバッグモード判定（M_Debug 未読込時の例外を回避）
'------------------------------------------------------------------------------
Private Function SafeIsDebugMode() As Boolean
    On Error Resume Next
    SafeIsDebugMode = M_Debug.IsDebugMode()
    On Error GoTo 0
End Function
