Imports System.Data.SqlClient
Imports Pharmacy.GlobalVariables

''' <summary>
''' Παράθυρο επιλογής φαρμάκου για ένα QR code που δεν βρέθηκε στη βάση.
''' Ο χρήστης ψάχνει με όνομα (ή σκανάρει το barcode της συσκευασίας) και διαλέγει το φάρμακο.
''' Η αντιστοίχιση QR → φάρμακο αποθηκεύεται από τον καλούντα (DrugQrCodeOverrides).
''' </summary>
Public Class frmPickDrugForQr
    Inherits Form

    Public Property SelectedApId As Integer
    Public Property SelectedApCode As String
    Public Property SelectedDescription As String
    Public Property SelectedPrice As Decimal?

    Private ReadOnly _gtin As String
    Private ReadOnly txtSearch As New TextBox()
    Private ReadOnly dgv As New DataGridView()
    Private ReadOnly btnOk As New Button()
    Private ReadOnly btnCancel As New Button()
    Private ReadOnly lblInfo As New Label()
    Private ReadOnly lblCount As New Label()
    Private WithEvents tmrSearch As New Timer() With {.Interval = 300}

    Public Sub New(gtin As String, Optional initialSearch As String = "")
        _gtin = gtin
        BuildUi()
        txtSearch.Text = initialSearch
    End Sub

    Private Sub BuildUi()
        Text = "Αντιστοίχιση QR code με φάρμακο"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(760, 520)
        MinimumSize = New Size(560, 380)
        Font = New Font("Segoe UI", 10.0F)
        KeyPreview = True
        ShowInTaskbar = False
        MinimizeBox = False

        lblInfo.AutoSize = False
        lblInfo.Dock = DockStyle.Top
        lblInfo.Height = 58
        lblInfo.Padding = New Padding(8, 6, 8, 0)
        lblInfo.Text = "Το QR code (κωδικός προϊόντος " & _gtin & ") δεν βρέθηκε στη βάση." & vbCrLf &
                       "Ψάξε το φάρμακο με το όνομα ή σκάναρε το barcode της συσκευασίας και διάλεξέ το. " &
                       "Την επόμενη φορά θα βρίσκεται αυτόματα."

        Dim pnlSearch As New Panel() With {.Dock = DockStyle.Top, .Height = 38, .Padding = New Padding(8, 4, 8, 4)}
        Dim lblSearch As New Label() With {.Text = "Αναζήτηση:", .AutoSize = True, .Dock = DockStyle.Left, .Padding = New Padding(0, 5, 6, 0)}
        txtSearch.Dock = DockStyle.Fill
        pnlSearch.Controls.Add(txtSearch)
        pnlSearch.Controls.Add(lblSearch)

        dgv.Dock = DockStyle.Fill
        dgv.ReadOnly = True
        dgv.AllowUserToAddRows = False
        dgv.AllowUserToDeleteRows = False
        dgv.AllowUserToResizeRows = False
        dgv.MultiSelect = False
        dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect
        dgv.RowHeadersVisible = False
        dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        dgv.BackgroundColor = SystemColors.Window

        Dim pnlButtons As New Panel() With {.Dock = DockStyle.Bottom, .Height = 46, .Padding = New Padding(8)}
        btnOk.Text = "Επιλογή"
        btnOk.Width = 110
        btnOk.Dock = DockStyle.Right
        btnCancel.Text = "Άκυρο"
        btnCancel.Width = 110
        btnCancel.Dock = DockStyle.Right
        btnCancel.DialogResult = DialogResult.Cancel
        lblCount.AutoSize = True
        lblCount.Dock = DockStyle.Left
        lblCount.Padding = New Padding(0, 6, 0, 0)
        lblCount.ForeColor = SystemColors.GrayText
        Dim spacer As New Panel() With {.Dock = DockStyle.Right, .Width = 8}
        pnlButtons.Controls.Add(lblCount)
        pnlButtons.Controls.Add(btnOk)
        pnlButtons.Controls.Add(spacer)
        pnlButtons.Controls.Add(btnCancel)

        Controls.Add(dgv)
        Controls.Add(pnlButtons)
        Controls.Add(pnlSearch)
        Controls.Add(lblInfo)

        CancelButton = btnCancel

        AddHandler txtSearch.TextChanged, Sub()
                                              tmrSearch.Stop()
                                              tmrSearch.Start()
                                          End Sub
        AddHandler txtSearch.KeyDown, AddressOf TxtSearch_KeyDown
        AddHandler dgv.CellDoubleClick, Sub(s, e) If e.RowIndex >= 0 Then AcceptSelection()
        AddHandler dgv.KeyDown, AddressOf Dgv_KeyDown
        AddHandler btnOk.Click, Sub() AcceptSelection()
        AddHandler Shown, Sub()
                              txtSearch.Focus()
                              txtSearch.SelectAll()
                              If txtSearch.Text.Trim() <> "" Then RunSearch()
                          End Sub
    End Sub

    Private Sub TxtSearch_KeyDown(sender As Object, e As KeyEventArgs)
        Select Case e.KeyCode
            Case Keys.Down
                If dgv.Rows.Count > 0 Then dgv.Focus()
                e.Handled = True
            Case Keys.Enter
                tmrSearch.Stop()
                RunSearch()
                ' Αν βρέθηκε ακριβώς ένα (π.χ. από barcode), επίλεξέ το απευθείας
                If dgv.Rows.Count = 1 Then AcceptSelection()
                e.Handled = True
                e.SuppressKeyPress = True
        End Select
    End Sub

    Private Sub Dgv_KeyDown(sender As Object, e As KeyEventArgs)
        If e.KeyCode = Keys.Enter Then
            AcceptSelection()
            e.Handled = True
            e.SuppressKeyPress = True
        End If
    End Sub

    Private Sub tmrSearch_Tick(sender As Object, e As EventArgs) Handles tmrSearch.Tick
        tmrSearch.Stop()
        RunSearch()
    End Sub

    ' Τα ονόματα των φαρμάκων είναι με λατινικούς χαρακτήρες: αν ο χρήστης γράφει με
    ' ελληνικό πληκτρολόγιο, μετατρέπουμε τα γράμματα στο αντίστοιχο λατινικό πλήκτρο.
    ' Ζεύγη "ελληνικό γράμμα → λατινικό πλήκτρο" της ελληνικής διάταξης πληκτρολογίου
    Private Shared ReadOnly GreekKeyMap As Dictionary(Of Char, Char) = BuildGreekKeyMap()

    Private Shared Function BuildGreekKeyMap() As Dictionary(Of Char, Char)
        Dim pairs As String() = {
            "ΑA", "ΒB", "ΨC", "ΔD", "ΕE", "ΦF", "ΓG", "ΗH", "ΙI", "ΞJ", "ΚK", "ΛL", "ΜM",
            "ΝN", "ΟO", "ΠP", "ΡR", "ΣS", "ΤT", "ΘU", "ΩV", "ΧX", "ΥY", "ΖZ",
            "αa", "βb", "ψc", "δd", "εe", "φf", "γg", "ηh", "ιi", "ξj", "κk", "λl", "μm",
            "νn", "οo", "πp", "ρr", "σs", "τt", "θu", "ωv", "ςw", "χx", "υy", "ζz",
            "άa", "έe", "ήh", "ίi", "όo", "ύy", "ώv", "ΆA", "ΈE", "ΉH", "ΊI", "ΌO", "ΎY", "ΏV"}
        Dim map As New Dictionary(Of Char, Char)
        For Each p In pairs
            map(p(0)) = p(1)
        Next
        Return map
    End Function

    Private Shared Function GreekToLatinKeys(s As String) As String
        Dim sb As New System.Text.StringBuilder(s.Length)
        For Each ch As Char In s
            Dim latin As Char
            sb.Append(If(GreekKeyMap.TryGetValue(ch, latin), latin, ch))
        Next
        Return sb.ToString()
    End Function

    Private Sub RunSearch()
        Dim raw As String = txtSearch.Text.Trim()
        dgv.DataSource = Nothing
        lblCount.Text = ""
        If raw.Length < 2 Then Exit Sub

        Dim dt As New DataTable()
        Try
            Using con As New SqlConnection(connectionstring)
                Using cmd As New SqlCommand()
                    cmd.Connection = con
                    Dim isBarcode As Boolean = raw.Length >= 8 AndAlso raw.All(AddressOf Char.IsDigit)

                    If isBarcode Then
                        cmd.CommandText =
                            "SELECT A.AP_ID, A.AP_CODE, A.AP_DESCRIPTION AS [Φάρμακο], A.AP_MORFI AS [Μορφή], A.AP_TIMH_LIAN AS [Λιανική] " &
                            "FROM dbo.APOTIKH_BARCODES B JOIN dbo.APOTIKH A ON A.AP_ID = B.BRAP_AP_ID " &
                            "WHERE B.BRAP_AP_BARCODE = @code OR A.AP_CODE = @code " &
                            "ORDER BY A.AP_DESCRIPTION, A.AP_MORFI"
                        cmd.Parameters.Add("@code", SqlDbType.VarChar, 50).Value = raw
                    Else
                        ' Κάθε λέξη πρέπει να υπάρχει στο όνομα ή στη μορφή (π.χ. "depon 1000")
                        Dim words = GreekToLatinKeys(raw).Split(New Char() {" "c}, StringSplitOptions.RemoveEmptyEntries)
                        Dim where As New List(Of String)
                        For i As Integer = 0 To Math.Min(words.Length, 5) - 1
                            where.Add($"(ISNULL(A.AP_DESCRIPTION,'') + ' ' + ISNULL(A.AP_MORFI,'')) LIKE @w{i}")
                            cmd.Parameters.Add($"@w{i}", SqlDbType.VarChar, 100).Value =
                                If(i = 0, "", "%") & words(i).Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") & "%"
                        Next
                        cmd.CommandText =
                            "SELECT TOP (300) A.AP_ID, A.AP_CODE, A.AP_DESCRIPTION AS [Φάρμακο], A.AP_MORFI AS [Μορφή], A.AP_TIMH_LIAN AS [Λιανική] " &
                            "FROM dbo.APOTIKH A WHERE " & String.Join(" AND ", where) & " " &
                            "ORDER BY A.AP_DESCRIPTION, A.AP_MORFI"
                    End If

                    Using da As New SqlDataAdapter(cmd)
                        da.Fill(dt)
                    End Using
                End Using
            End Using
        Catch ex As Exception
            lblCount.Text = "Σφάλμα αναζήτησης: " & ex.Message
            Exit Sub
        End Try

        dgv.DataSource = dt
        If dgv.Columns.Contains("AP_ID") Then dgv.Columns("AP_ID").Visible = False
        If dgv.Columns.Contains("AP_CODE") Then dgv.Columns("AP_CODE").Visible = False
        If dgv.Columns.Contains("Φάρμακο") Then dgv.Columns("Φάρμακο").FillWeight = 45
        If dgv.Columns.Contains("Μορφή") Then dgv.Columns("Μορφή").FillWeight = 40
        If dgv.Columns.Contains("Λιανική") Then
            With dgv.Columns("Λιανική")
                .FillWeight = 15
                .DefaultCellStyle.Format = "0.00"
                .DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
            End With
        End If
        lblCount.Text = If(dt.Rows.Count >= 300, "Πάνω από 300 αποτελέσματα, γράψε περισσότερα",
                           dt.Rows.Count & " αποτελέσματα")
    End Sub

    Private Sub AcceptSelection()
        If dgv.CurrentRow Is Nothing Then Exit Sub
        Dim r = DirectCast(dgv.CurrentRow.DataBoundItem, DataRowView).Row

        SelectedApId = Convert.ToInt32(r("AP_ID"))
        SelectedApCode = Convert.ToString(r("AP_CODE"))
        SelectedDescription = (Convert.ToString(r("Φάρμακο")).Trim() & " " & Convert.ToString(r("Μορφή")).Trim()).Trim()
        SelectedPrice = If(IsDBNull(r("Λιανική")), CType(Nothing, Decimal?), Convert.ToDecimal(r("Λιανική")))

        Dim msg = $"Να αντιστοιχιστεί το QR code με το:{vbCrLf}{vbCrLf}{SelectedDescription}" &
                  If(SelectedPrice.HasValue, $"  ({SelectedPrice.Value:0.00} €)", "") & ";"
        If MessageBox.Show(Me, msg, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) <> DialogResult.Yes Then Exit Sub

        DialogResult = DialogResult.OK
        Close()
    End Sub

End Class
