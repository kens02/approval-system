VERSION 5.00
Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F_DecisionDialog
   Caption         =   "決裁操作"
   ClientHeight    =   3600
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   6000
   OleObjectBlob   =   "F_DecisionDialog.frx":0000
   StartUpPosition =   1  'オーナー フォームの中央
End
Attribute VB_Name = "F_DecisionDialog"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
'==============================================================================
' UserForm: F_DecisionDialog
' 概要    : 承認・差戻時のコメント入力ダイアログ
'           Prompt(action, applicationId) でコメント文字列を返す
'           （キャンセル時は "__CANCEL__"）
' 備考    : 必要なコントロール
'           - Label     : lblTitle, lblAppNumber, lblApplicant, lblContent
'           - TextBox   : txtComment (Multiline=True)
'           - CheckBox  : chkProxy
'           - CommandButton : btnExecute (Default), btnCancel (Cancel)
'==============================================================================
Option Explicit

Private m_result As String                      ' 戻り値（コメント or "__CANCEL__"）
Private m_action As String                      ' "承認" / "差し戻し"

'------------------------------------------------------------------------------
' 関数: Prompt
' 機能 : ダイアログを表示し、コメントを取得する
' 引数 : action        - "承認" または "差し戻し"
'        applicationId - 表示用に内容を読み込むためのID
' 戻値 : 入力されたコメント。キャンセル時は "__CANCEL__"
'------------------------------------------------------------------------------
Public Function Prompt(ByVal action As String, ByVal applicationId As String) As String
    m_action = action
    On Error Resume Next
    Me.caption = action
    Me.lblTitle.caption = action & "操作"

    Dim app As C_Application                    ' 表示対象申請
    Set app = M_Application.Load(applicationId)
    If Not app Is Nothing Then
        Me.lblAppNumber.caption = "申請番号: " & app.ApplicationNumber
        Me.lblApplicant.caption = "申請者: " & M_Application.GetApplicantName(app)
        Me.lblContent.caption = BuildContentSummary(app)
    End If
    Me.txtComment.Text = ""
    Me.chkProxy.Visible = M_Auth.IsAuthorized(AuthLevel_Admin)
    On Error GoTo 0

    Me.Show vbModal
    Prompt = m_result
End Function

'------------------------------------------------------------------------------
' イベント: btnExecute_Click
' 機能    : 実行ボタン押下時の処理
'           差し戻し時はコメント必須をチェック
'------------------------------------------------------------------------------
Private Sub btnExecute_Click()
    Dim comment As String
    comment = Trim$(Me.txtComment.Text)
    If m_action = "差し戻し" And Len(comment) = 0 Then
        MsgBox "差し戻しコメントは必須です", vbExclamation
        Exit Sub
    End If
    m_result = Me.txtComment.Text
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' イベント: btnCancel_Click
' 機能    : キャンセル時。"__CANCEL__" を返す
'------------------------------------------------------------------------------
Private Sub btnCancel_Click()
    m_result = "__CANCEL__"
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' イベント: UserForm_QueryClose
' 機能    : × ボタンで閉じてもキャンセル扱い
'------------------------------------------------------------------------------
Private Sub UserForm_QueryClose(Cancel As Integer, CloseMode As Integer)
    If Len(m_result) = 0 Then m_result = "__CANCEL__"
End Sub

'------------------------------------------------------------------------------
' 関数: BuildContentSummary
' 機能 : 申請内容のサマリ文字列を組み立てる（表示用）
'------------------------------------------------------------------------------
Private Function BuildContentSummary(ByVal app As C_Application) As String
    Dim s As String                             ' 結果バッファ
    s = "区分: 年次有給休暇" & vbCrLf
    s = s & "取得: "
    On Error Resume Next
    s = s & Format$(app.LeaveDateFrom, "yyyy/mm/dd")
    If app.LeaveDateFrom <> app.LeaveDateTo Then
        s = s & " ～ " & Format$(app.LeaveDateTo, "yyyy/mm/dd")
    End If
    If app.TakeUnit = "hour" Then
        s = s & "  " & Format$(app.LeaveTimeFrom, "hh:nn") & "～" & Format$(app.LeaveTimeTo, "hh:nn")
    End If
    On Error GoTo 0
    BuildContentSummary = s
End Function
