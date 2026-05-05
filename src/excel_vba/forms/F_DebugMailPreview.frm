VERSION 5.00
Begin {C62A69F0-16DC-11CE-9E98-00AA00574A4F} F_DebugMailPreview
   Caption         =   "[DEBUG] メール送信プレビュー"
   ClientHeight    =   5400
   ClientLeft      =   45
   ClientTop       =   330
   ClientWidth     =   7200
   OleObjectBlob   =   "F_DebugMailPreview.frx":0000
   StartUpPosition =   1  'オーナー フォームの中央
End
Attribute VB_Name = "F_DebugMailPreview"
Attribute VB_GlobalNameSpace = False
Attribute VB_Creatable = False
Attribute VB_PredeclaredId = True
Attribute VB_Exposed = False
'==============================================================================
' UserForm: F_DebugMailPreview
' 概要    : デバッグモード時のメール送信プレビュー（実送信なし）
'           SetData(toAddr, subject, body, isHtml) で表示内容を設定
' 備考    : 必要なコントロール
'           TextBox: txtTo, txtSubject, txtBody (Multiline=True, ScrollBars=Vertical)
'           Label  : lblFormat
'           CommandButton: btnCopy, btnClose
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: SetData
' 機能       : 表示するメール情報を設定する
' 引数       : toAddr  - 宛先
'              subject - 件名
'              body    - 本文
'              isHtml  - HTML形式か
'------------------------------------------------------------------------------
Public Sub SetData(ByVal toAddr As String, ByVal subject As String, _
                   ByVal body As String, ByVal isHtml As Boolean)
    On Error Resume Next
    Me.txtTo.Text = toAddr
    Me.txtSubject.Text = subject
    Me.txtBody.Text = body
    Me.lblFormat.caption = IIf(isHtml, "形式: HTML", "形式: プレーンテキスト")
    On Error GoTo 0
End Sub

'------------------------------------------------------------------------------
' イベント: btnCopy_Click
' 機能    : メール内容をクリップボードにコピーする
'------------------------------------------------------------------------------
Private Sub btnCopy_Click()
    Dim s As String                             ' クリップボード送信用文字列
    s = "宛先: " & Me.txtTo.Text & vbCrLf & _
        "件名: " & Me.txtSubject.Text & vbCrLf & _
        String(40, "-") & vbCrLf & Me.txtBody.Text

    ' MSForms.DataObject 経由でコピー（IE 非依存・Windows 11 対応）
    ' CLSID {1C3B4210-...} は MSForms.DataObject の ProgID 代替
    On Error GoTo CopyFailed
    Dim obj As Object
    Set obj = CreateObject("new:{1C3B4210-F441-11CE-B9EA-00AA006B1A69}")
    obj.SetText s
    obj.PutInClipboard
    MsgBox "クリップボードにコピーしました", vbInformation
    Exit Sub
CopyFailed:
    MsgBox "クリップボードへのコピーに失敗しました: " & Err.Description, vbExclamation
End Sub

'------------------------------------------------------------------------------
' イベント: btnClose_Click
' 機能    : ダイアログを閉じる
'------------------------------------------------------------------------------
Private Sub btnClose_Click()
    Me.Hide
End Sub
