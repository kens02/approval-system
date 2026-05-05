VERSION 5.00
Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F_PasswordPrompt
   Caption         =   "認証"
   ClientHeight    =   2400
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   5400
   OleObjectBlob   =   "F_PasswordPrompt.frx":0000
   StartUpPosition =   1  'オーナー フォームの中央
End
Attribute VB_Name = "F_PasswordPrompt"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
'==============================================================================
' UserForm: F_PasswordPrompt
' 概要    : パスワード入力ダイアログ
'           Prompt(caption) で呼び出し、入力された平文を返す
' 備考    : 取り込み後、VBE 上で以下のコントロールを手動配置すること
'           - Label    : lblCaption
'           - TextBox  : txtPassword (PasswordChar = "●")
'           - CommandButton : btnOk (Default = True),  btnCancel (Cancel = True)
'==============================================================================
Option Explicit

Private m_result As String                      ' 入力結果（Cancel 時は空）

'------------------------------------------------------------------------------
' 関数: Prompt
' 機能 : ダイアログを表示してパスワードを取得する
' 引数 : caption - ラベルに表示するテキスト
' 戻値 : 入力された平文（キャンセル時は空文字列）
'------------------------------------------------------------------------------
Public Function Prompt(ByVal caption As String) As String
    On Error Resume Next
    Me.lblCaption.caption = caption
    Me.txtPassword.PasswordChar = "●"
    Me.txtPassword.Text = ""
    On Error GoTo 0
    Me.Show vbModal
    Prompt = m_result
End Function

'------------------------------------------------------------------------------
' イベント: btnOk_Click
' 機能    : OK ボタン押下時。入力値を保持してフォームを隠す
'------------------------------------------------------------------------------
Private Sub btnOk_Click()
    m_result = Me.txtPassword.Text
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' イベント: btnCancel_Click
' 機能    : Cancel ボタン押下時。空文字を返す
'------------------------------------------------------------------------------
Private Sub btnCancel_Click()
    m_result = ""
    Me.Hide
End Sub

'------------------------------------------------------------------------------
' イベント: UserForm_QueryClose
' 機能    : ×ボタンで閉じられた場合もキャンセル扱い
'------------------------------------------------------------------------------
Private Sub UserForm_QueryClose(Cancel As Integer, CloseMode As Integer)
    m_result = ""
End Sub
