Attribute VB_Name = "ImportAllModules"
'==============================================================================
' モジュール: ImportAllModules（補助マクロ）
' 概要      : src/excel_vba/ 配下の VBA ソースを一括取り込みする
' 使用条件  : Excel オプション →「VBA プロジェクトオブジェクトモデルへの
'             アクセスを信頼する」を有効化していること
' 使い方    : VBE の標準モジュールに本コードを貼り付け、ImportAll を実行
'==============================================================================
Option Explicit

'------------------------------------------------------------------------------
' プロシージャ: ImportAll
' 機能       : 標準モジュール / クラスモジュール / UserForm を順番にインポートする
' 備考       : 既存の同名モジュールがあれば事前に削除してから取り込む
'------------------------------------------------------------------------------
Public Sub ImportAll()
    Dim baseDir As String                       ' src/excel_vba/ の絶対パス
    baseDir = InputBox("src/excel_vba/ の絶対パスを入力してください" & vbCrLf & _
                       "例: C:\dev\承認決済システム\src\excel_vba", _
                       "VBAインポート")
    If Len(baseDir) = 0 Then Exit Sub
    If Right$(baseDir, 1) <> Application.PathSeparator Then
        baseDir = baseDir & Application.PathSeparator
    End If

    On Error GoTo Failed
    ImportFromFolder baseDir & "modules" & Application.PathSeparator, "*.bas"
    ImportFromFolder baseDir & "classes" & Application.PathSeparator, "*.cls"
    ImportFromFolder baseDir & "forms" & Application.PathSeparator, "*.frm"
    MsgBox "VBA インポート完了", vbInformation
    Exit Sub
Failed:
    MsgBox "インポート失敗: " & Err.Description, vbCritical
End Sub

'------------------------------------------------------------------------------
' プロシージャ: ImportFromFolder
' 機能       : 指定フォルダ内の VBA ソースを順次取り込む
' 引数       : folderPath - 対象フォルダパス
'              pattern    - 拡張子パターン（例: *.bas）
'------------------------------------------------------------------------------
Private Sub ImportFromFolder(ByVal folderPath As String, ByVal pattern As String)
    If Len(Dir(folderPath, vbDirectory)) = 0 Then Exit Sub

    Dim file As String                          ' 対象ファイル名
    Dim moduleName As String                    ' 取り込み後のモジュール名
    Dim vbProj As Object                        ' VBProject

    Set vbProj = ThisWorkbook.VBProject
    file = Dir(folderPath & pattern)
    Do While Len(file) > 0
        moduleName = ModuleNameFromFile(file)
        ' 既存モジュールがあれば削除
        On Error Resume Next
        vbProj.VBComponents.Remove vbProj.VBComponents(moduleName)
        On Error GoTo 0
        ' インポート
        vbProj.VBComponents.Import folderPath & file
        file = Dir
    Loop
End Sub

'------------------------------------------------------------------------------
' 関数: ModuleNameFromFile
' 機能 : ファイル名 (foo.bas) からモジュール名 (foo) を取り出す
'------------------------------------------------------------------------------
Private Function ModuleNameFromFile(ByVal fileName As String) As String
    Dim p As Long                               ' 拡張子の位置
    p = InStrRev(fileName, ".")
    If p = 0 Then
        ModuleNameFromFile = fileName
    Else
        ModuleNameFromFile = Left$(fileName, p - 1)
    End If
End Function
