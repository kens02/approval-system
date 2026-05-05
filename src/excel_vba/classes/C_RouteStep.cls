VERSION 1.0 CLASS
BEGIN
  MultiUse = -1  'True
END
Attribute VB_Name = "C_RouteStep"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = False
Attribute VB_Exposed = False
'==============================================================================
' クラス: C_RouteStep
' 概要  : 決裁ルートの1ステップを表すDTO
'==============================================================================
Option Explicit

Public StepId As String                         ' GUID
Public RouteId As String                        ' 親ルートID
Public StepOrder As Long                        ' ステップ順序（1始まり）
Public StepType As String                       ' consulted / approval / decision
Public AssigneeUserId As String                 ' 担当者ID
Public AssigneeDisplayName As String            ' 担当者表示名（参照値）
Public AssigneeEmail As String                  ' 担当者メール（参照値）
