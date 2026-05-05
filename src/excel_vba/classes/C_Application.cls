VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "C_Application"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
'==============================================================================
' クラス: C_Application
' 概要  : 申請ドメインオブジェクト（申請リスト＋休暇詳細を1まとめにしたDTO）
'         M_Application.Load / Save で利用される
'==============================================================================
Option Explicit

' --- 申請メイン（申請リストシート相当） ---
Public Id As String                             ' application_id (GUID)
Public ApplicationNumber As String              ' yyyy-mm-NNNN
Public ApplicantUserId As String                ' 申請者ID
Public ApplicantDisplayName As String           ' 申請者表示名（参照値）
Public RouteId As String                        ' 適用される決裁ルートID（実行時に解決）
Public ApplicationType As String                ' leave_annual_paid 等
Public Status As String                         ' draft / in_progress / decided / closed / rejected / cancelled
Public CurrentStepOrder As Long                 ' 現在処理中のステップ番号
Public ParentApplicationId As String            ' 差し戻し元の申請ID（NULLは初回）
Public IsDeleted As Boolean                     ' ソフトデリートフラグ
Public SubmittedAt As Variant                   ' 提出日時（未提出は Empty）
Public DecidedAt As Variant                     ' 決裁日時
Public ClosedAt As Variant                      ' クローズ日時
Public ClosedByUserId As String                 ' クローズ実施者
Public CreatedAt As Date                        ' 作成日時
Public UpdatedAt As Date                        ' 更新日時

' --- 休暇申請詳細（休暇詳細シート相当・取り回しのため展開） ---
Public LeaveType As String                      ' annual_paid_leave
Public TakeUnit As String                       ' hour / day
Public LeaveDateFrom As Variant                 ' 取得開始日
Public LeaveDateTo As Variant                   ' 取得終了日
Public LeaveTimeFrom As Variant                 ' 取得開始時刻（時間取得時のみ）
Public LeaveTimeTo As Variant                   ' 取得終了時刻
Public TotalMinutes As Long                     ' 合計分数
Public TotalDays As Double                      ' 日換算
Public Reason As String                         ' 休暇理由
Public Remarks As String                        ' 備考

'------------------------------------------------------------------------------
' 関数: Clone
' 機能 : 自身を複製した新規インスタンスを返す（差し戻し時の複製で使用）
'        Id / ApplicationNumber / Status / 監査用日時はリセットする
'------------------------------------------------------------------------------
Public Function Clone() As C_Application
    Dim c As C_Application                      ' 複製先インスタンス
    Set c = New C_Application

    c.ApplicantUserId = Me.ApplicantUserId
    c.ApplicantDisplayName = Me.ApplicantDisplayName
    c.RouteId = Me.RouteId
    c.ApplicationType = Me.ApplicationType
    c.Status = "draft"                          ' 複製は常に下書き
    c.CurrentStepOrder = 0
    c.ParentApplicationId = Me.Id               ' 元申請をリンク

    c.LeaveType = Me.LeaveType
    c.TakeUnit = Me.TakeUnit
    c.LeaveDateFrom = Me.LeaveDateFrom
    c.LeaveDateTo = Me.LeaveDateTo
    c.LeaveTimeFrom = Me.LeaveTimeFrom
    c.LeaveTimeTo = Me.LeaveTimeTo
    c.TotalMinutes = Me.TotalMinutes
    c.TotalDays = Me.TotalDays
    c.Reason = Me.Reason
    c.Remarks = Me.Remarks
    Set Clone = c
End Function
