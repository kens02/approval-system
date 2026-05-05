Attribute VB_Name = "M_Util"
'==============================================================================
' モジュール: M_Util
' 概要      : 汎用ユーティリティ関数群
'             GUID 生成、SHA-256 ハッシュ化、申請番号採番、日時/CSV整形
'==============================================================================
Option Explicit

' --- モジュール内定数 ---
Public Const COMMON_SHEET_PROTECTION_PWD As String = "_xl_protect_default_"  ' 共通シート保護パスワード（運用者には知らせない難読化用）

'------------------------------------------------------------------------------
' 関数: NewGuid
' 機能 : GUID（36文字のハイフン区切り文字列）を生成して返す
' 戻値 : String  例) "1E3A4B89-...."
'------------------------------------------------------------------------------
Public Function NewGuid() As String
    Dim raw As String                          ' 生成された生のGUID文字列
    raw = CreateObject("Scriptlet.TypeLib").Guid
    NewGuid = LCase$(Mid$(raw, 2, 36))
End Function

'------------------------------------------------------------------------------
' 関数: HashPassword
' 機能 : 平文パスワードを SHA-256 + salt でハッシュ化して16進文字列を返す
' 引数 : plain  - 平文パスワード
'        salt   - ソルト（環境設定の password.salt）
' 戻値 : String  64文字の16進ハッシュ
'------------------------------------------------------------------------------
Public Function HashPassword(ByVal plain As String, ByVal salt As String) As String
    Dim utf8 As Object                         ' UTF-8 エンコーダ（.NET COM）
    Dim sha As Object                          ' SHA-256 ハッシュ計算オブジェクト
    Dim bytes() As Byte                        ' ハッシュ結果のバイト列

    Set utf8 = CreateObject("System.Text.UTF8Encoding")
    Set sha = CreateObject("System.Security.Cryptography.SHA256Managed")

    bytes = sha.ComputeHash_2(utf8.GetBytes_4(salt & ":" & plain))
    HashPassword = ByteArrayToHex(bytes)
End Function

'------------------------------------------------------------------------------
' 関数: ByteArrayToHex
' 機能 : バイト配列を小文字の16進文字列に変換する
' 引数 : b  - バイト配列
' 戻値 : String  16進数文字列（小文字）
'------------------------------------------------------------------------------
Private Function ByteArrayToHex(ByRef b() As Byte) As String
    Dim sb As String                            ' 結果蓄積用バッファ
    Dim i As Long                               ' ループインデックス

    For i = LBound(b) To UBound(b)
        sb = sb & Right$("0" & Hex(b(i)), 2)
    Next i
    ByteArrayToHex = LCase$(sb)
End Function

'------------------------------------------------------------------------------
' 関数: GenApplicationNumber
' 機能 : 申請番号 yyyy-mm-NNNN を採番する（環境設定のカウンタを更新）
' 戻値 : String  例) "2026-05-0001"
' 備考 : 環境設定シートのキー "app.next_seq.{yyyy-mm}" を 1 加算して保存
'------------------------------------------------------------------------------
Public Function GenApplicationNumber() As String
    Dim ym As String                            ' 採番対象の年月（yyyy-mm）
    Dim seqKey As String                        ' 環境設定キー
    Dim seq As Long                             ' 連番

    ym = Format$(Now, "yyyy-mm")
    seqKey = "app.next_seq." & ym
    seq = CLng(M_Settings.GetString(seqKey, "0")) + 1
    M_Settings.SetString seqKey, CStr(seq)
    GenApplicationNumber = ym & "-" & Format$(seq, "0000")
End Function

'------------------------------------------------------------------------------
' 関数: ToIso
' 機能 : 日時値を ISO 8601（yyyy-mm-ddTHH:nn:ss）形式の文字列に整形する
' 引数 : v  - 日時 / 空 / NULL
' 戻値 : String  空値の場合は空文字列
'------------------------------------------------------------------------------
Public Function ToIso(ByVal v As Variant) As String
    If IsEmpty(v) Or IsNull(v) Then Exit Function
    If VarType(v) = vbString Then
        If v = "" Then Exit Function
    End If
    On Error Resume Next
    ToIso = Format$(CDate(v), "yyyy-mm-dd") & "T" & Format$(CDate(v), "hh:nn:ss")
    On Error GoTo 0
End Function

'------------------------------------------------------------------------------
' 関数: NowString
' 機能 : 現在日時を yyyy-mm-dd hh:nn:ss 形式で返す（ログ用）
'------------------------------------------------------------------------------
Public Function NowString() As String
    NowString = Format$(Now, "yyyy-mm-dd hh:nn:ss")
End Function

'------------------------------------------------------------------------------
' 関数: BoolToStr
' 機能 : 真偽値を "TRUE" / "FALSE" の文字列に変換する（シート保存用）
'------------------------------------------------------------------------------
Public Function BoolToStr(ByVal v As Variant) As String
    If IsEmpty(v) Or IsNull(v) Then BoolToStr = "FALSE": Exit Function
    BoolToStr = IIf(CBool(v), "TRUE", "FALSE")
End Function

'------------------------------------------------------------------------------
' 関数: StrToBool
' 機能 : "TRUE"/"FALSE" 文字列を真偽値に変換する
'------------------------------------------------------------------------------
Public Function StrToBool(ByVal v As Variant) As Boolean
    If IsEmpty(v) Or IsNull(v) Then Exit Function
    Select Case UCase$(Trim$(CStr(v)))
        Case "TRUE", "1", "YES": StrToBool = True
        Case Else:               StrToBool = False
    End Select
End Function

'------------------------------------------------------------------------------
' 関数: JoinCsv
' 機能 : 配列を CSV 1行文字列に整形する（カンマ・改行・引用符をエスケープ）
' 引数 : arr  - 文字列配列または Variant 配列
' 戻値 : String  CSV 1行
'------------------------------------------------------------------------------
Public Function JoinCsv(ByRef arr As Variant) As String
    Dim out As String                           ' 出力バッファ
    Dim i As Long                               ' インデックス
    Dim val As String                           ' 各セル値（エスケープ後）

    For i = LBound(arr) To UBound(arr)
        val = CStr(arr(i))
        If InStr(val, ",") + InStr(val, """") + InStr(val, vbLf) + InStr(val, vbCr) > 0 Then
            val = """" & Replace(val, """", """""") & """"
        End If
        If i = LBound(arr) Then
            out = val
        Else
            out = out & "," & val
        End If
    Next i
    JoinCsv = out
End Function

'------------------------------------------------------------------------------
' 関数: GetWindowsUserName
' 機能 : Windows ログオン名を取得する
'------------------------------------------------------------------------------
Public Function GetWindowsUserName() As String
    GetWindowsUserName = Environ("USERNAME")
End Function

'------------------------------------------------------------------------------
' 関数: SafeCStr
' 機能 : セル値を文字列化する（Empty/Nullを空文字列に変換）
'------------------------------------------------------------------------------
Public Function SafeCStr(ByVal v As Variant) As String
    If IsEmpty(v) Or IsNull(v) Then Exit Function
    SafeCStr = CStr(v)
End Function

'------------------------------------------------------------------------------
' 関数: SafeCDate
' 機能 : セル値を日付化する（不正値は Empty を返す）
'------------------------------------------------------------------------------
Public Function SafeCDate(ByVal v As Variant) As Variant
    If IsEmpty(v) Or IsNull(v) Then Exit Function
    If VarType(v) = vbString Then
        If Trim$(v) = "" Then Exit Function
    End If
    On Error Resume Next
    SafeCDate = CDate(v)
    On Error GoTo 0
End Function
