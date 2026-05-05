VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "C_LeaveDetail"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
'==============================================================================
' クラス: C_LeaveDetail
' 概要  : 休暇詳細単独で扱うときのDTO
'         （C_Application が休暇詳細フィールドを内包しているため通常未使用。
'           将来の指導受け申請等の拡張で休暇詳細が独立する場面用）
'==============================================================================
Option Explicit

Public Id As String                             ' leave_id (GUID)
Public ApplicationId As String                  ' 紐づく申請ID
Public LeaveType As String                      ' annual_paid_leave 等
Public TakeUnit As String                       ' hour / day
Public DateFrom As Variant                      ' 取得開始日
Public DateTo As Variant                        ' 取得終了日
Public TimeFrom As Variant                      ' 取得開始時刻
Public TimeTo As Variant                        ' 取得終了時刻
Public TotalMinutes As Long                     ' 合計分数
Public TotalDays As Double                      ' 日換算
Public Reason As String                         ' 理由
Public Remarks As String                        ' 備考
