Imports Pharmacy.GlobalFunctions
Imports Pharmacy.GlobalVariables
Imports System.Data.SqlClient
Imports System.Windows.Forms.Timer
Imports System.Threading.Timer
Imports System.Globalization
Imports System.Threading
Imports System.Reflection.Emit


Public Class frmChooseParadrugFromCatalog

    Private _resolvedDrugQrApId As Integer = 0

    Private Function GetMorfesList(ByVal mode As String) As Integer

        Dim myTot As Integer
        Dim Description As String = ""

        Try
            Description = dgvParaDrugs.SelectedRows(0).Cells(0).Value
            '����������� �� ����� ��������� �� ���� ��� �� �������� �� ���� SQL Transact
            Description = Replace(Description, "e's", "e''''s")
        Catch ex As Exception
        End Try

        If mode = "name" Then
            stringDTG = "SELECT [AP_MORFI], [AP_TIMH_XON], [AP_TIMH_LIAN], [AP_CODE], [AP_ID], [BRAP_AP_BARCODE] " &
                        "FROM APOTIKH left JOIN APOTIKH_BARCODES ON APOTIKH.AP_ID = APOTIKH_BARCODES.BRAP_AP_ID " &
                        "WHERE AP_DESCRIPTION = '" & Description & "' " &
                        "ORDER BY [AP_MORFI]"

        ElseIf mode = "barcode" Then
            stringDTG = "SELECT [AP_MORFI], [AP_TIMH_XON], [AP_TIMH_LIAN], [AP_CODE], [AP_ID], [BRAP_AP_BARCODE] " &
                        "FROM APOTIKH left JOIN APOTIKH_BARCODES ON APOTIKH.AP_ID = APOTIKH_BARCODES.BRAP_AP_ID " &
                        "WHERE BRAP_AP_BARCODE = '" & txtSearchParaDrugsByName.Text & "' " &
                        "ORDER BY [AP_MORFI]"
        ElseIf mode = "qrcode" Then
            If _resolvedDrugQrApId > 0 Then
                stringDTG = "SELECT [AP_MORFI], [AP_TIMH_XON], [AP_TIMH_LIAN], [AP_CODE], [AP_ID], ISNULL([APQ_PRODUCT_CODE], '" & txtSearchParaDrugsByName.Text & "') AS [APQ_PRODUCT_CODE] " &
                            "FROM APOTIKH left JOIN APOTIKH_QRCODES ON APOTIKH.AP_ID = APOTIKH_QRCODES.APQ_AP_ID " &
                            "WHERE APOTIKH.AP_ID = " & _resolvedDrugQrApId & " " &
                            "ORDER BY [AP_MORFI]"
            Else
                stringDTG = "SELECT [AP_MORFI], [AP_TIMH_XON], [AP_TIMH_LIAN], [AP_CODE], [AP_ID], [APQ_PRODUCT_CODE] " &
                            "FROM APOTIKH left JOIN APOTIKH_QRCODES ON APOTIKH.AP_ID = APOTIKH_QRCODES.APQ_AP_ID " &
                            "WHERE APQ_PRODUCT_CODE = '" & txtSearchParaDrugsByName.Text & "' " &
                            "ORDER BY [AP_MORFI]"
            End If

        End If

                myTot = FillDatagrid(dgvMorfes, bsMorfesNew, {"Μορφή", "Χονδρ.", "Λιαν."}, {240, 40, 40}, {"0", "F2", "F2"}, {})

        For Each row As DataGridViewRow In dgvMorfes.Rows
            If row.IsNewRow Then Continue For

            Dim apCode As String = Convert.ToString(row.Cells(3).Value)
            Dim baseXondr As Decimal = 0D
            Decimal.TryParse(Convert.ToString(row.Cells(1).Value), baseXondr)
            row.Cells(1).Value = GetEffectiveDrugXondr(apCode, baseXondr)
        Next

        Return myTot

    End Function


    Private Function GetParaDrugsList(ByVal mode As String) As Integer
        Dim qrCode As String
        Dim myTot As Integer, stringDTG_qr As String

        _loadingParaDrugsList = True

        If mode = "name" Then
            stringDTG = "SELECT distinct REPLACE([AP_DESCRIPTION],'''''','''') " &
                           "FROM [dbo].[APOTIKH] " &
                           "WHERE AP_DESCRIPTION like '%" & txtSearchParaDrugsByName.Text & "%' " &
                           "ORDER BY REPLACE([AP_DESCRIPTION],'''''','''')"
        ElseIf mode = "barcode" Then
            stringDTG = "SELECT distinct [AP_DESCRIPTION] " &
                           "FROM APOTIKH left JOIN APOTIKH_BARCODES ON APOTIKH.AP_ID = APOTIKH_BARCODES.BRAP_AP_ID " &
                           "WHERE BRAP_AP_BARCODE like '%" & txtSearchParaDrugsByName.Text & "%' " &
                           "ORDER BY [AP_DESCRIPTION]"
        ElseIf mode = "qrcode" Then

            'If newString Is Nothing Then
            '    newString = txtSearchParaDrugsByName.Text
            'Else

            'End If
            'qrCode = GetQRFromScannedCode(newString)

            If _resolvedDrugQrApId > 0 Then
                stringDTG = "SELECT distinct [AP_DESCRIPTION] " &
                               "FROM APOTIKH " &
                               "WHERE AP_ID = " & _resolvedDrugQrApId & " " &
                               "ORDER BY [AP_DESCRIPTION]"
            Else
                stringDTG = "SELECT distinct [AP_DESCRIPTION] " &
                               "FROM APOTIKH left JOIN APOTIKH_QRCODES ON APOTIKH.AP_ID = APOTIKH_QRCODES.APQ_AP_ID " &
                               "WHERE APQ_PRODUCT_CODE = '" & txtSearchParaDrugsByName.Text & "' " &
                               "ORDER BY [AP_DESCRIPTION]"
            End If
        End If


        myTot = FillDatagrid(dgvParaDrugs, bsDrugsNew, {"Προϊόν"}, {320}, {"0"}, {})


        ' ����������� ������
        Select Case myTot
            Case 0

                rtxtParadrugsMessage.Text = "Δεν βρέθηκαν προϊόντα"

            Case 1

                rtxtParadrugsMessage.Text = "Βρέθηκε 1 προϊόν"

                ' ������� �� ������� ����� ��� ������
                HightlightInRichTextBox(rtxtParadrugsMessage, {"1"})

            Case Is > 1

                rtxtParadrugsMessage.Text = "Βρέθηκαν " & myTot.ToString & " προϊόντα"

                ' ������� �� ������� ����� ��� ������
                HightlightInRichTextBox(rtxtParadrugsMessage, {myTot.ToString})

        End Select

        _loadingParaDrugsList = False

        Return myTot



    End Function





    ' Προσθήκη στις Ανταλλαγές καταχώρησης από το «Τιμές & Λήξεις» (PricesParadrugs).
    ' Η χονδρική αποθηκεύεται στη γραμμή της ανταλλαγής, άρα οι παλιές ανταλλαγές δεν αλλάζουν
    ' όταν αλλάξει αργότερα η τιμή στο «Τιμές & Λήξεις».
    Private Sub AddCustomParadrugToExchanges(custom As CustomParadrugInfo)
        Dim qnt As Integer = 1
        Integer.TryParse(txtQuantity.Text, qnt)
        If qnt <= 0 Then qnt = 1

        ' ΦΠΑ: από το είδος του Pharmakon αν υπάρχει κωδικός, αλλιώς 24% (όπως τα μη-φάρμακα)
        Dim fpa As Decimal = 24D
        If custom.ApCode <> "" Then
            Try
                Dim p As Decimal
                If Decimal.TryParse(frmCustomers.GetPercentFromDrug(custom.ApCode), p) AndAlso p > 0D Then fpa = p
            Catch
            End Try
        End If

        Dim fromTo As Integer = If(ExchangesGivenOrTaken = "given", 0, 1)
        frmCustomers.AddExchangeDirect(custom.Name, custom.ApCode, custom.Xondr.Value, qnt, fpa, fromTo)

        lblChooseParadrugFromCatalog_info.Text =
            If(ExchangesGivenOrTaken = "given", "Προστέθηκε στα δοθέντα: ", "Προστέθηκε στα ληφθέντα: ") &
            custom.Name & " (" & custom.Xondr.Value.ToString("0.00") & " €, από Τιμές & Λήξεις)"
        lblChooseParadrugFromCatalog_info.Visible = True

        frmCustomers.Enabled = True
        ClearDatagrids()
        txtQuantity.Text = "1"
        txtSearchParaDrugsByName.Select()
    End Sub

    ' frmChooseParadrugFromCatalog.vb
    Private Sub AddToExchangesDrugFromBarcode()

        If dgvParaDrugs.SelectedRows.Count = 0 OrElse dgvMorfes.SelectedRows.Count = 0 Then Exit Sub

        ' ������� ��������� ��� �� ��� grids
        Dim baseName As String = ""
        Dim morfi As String = ""
        Dim apCode As String = ""
        Dim unitXondr As Decimal = 0D

        Try
            baseName = CStr(dgvParaDrugs.SelectedRows(0).Cells(0).Value)
        Catch : End Try

        Try
            morfi = CStr(dgvMorfes.SelectedRows(0).Cells(0).Value) ' AP_MORFI
        Catch : End Try

        Try
            apCode = CStr(dgvMorfes.SelectedRows(0).Cells(3).Value) ' AP_CODE
        Catch : End Try

        Try
            unitXondr = CDec(dgvMorfes.SelectedRows(0).Cells(1).Value) ' effective ��������
        Catch : End Try

        unitXondr = GetEffectiveDrugXondr(apCode, unitXondr)

        ' �������� ��� textbox (fallback: 1)
        Dim qnt As Integer = 1
        Integer.TryParse(txtQuantity.Text, qnt)
        If qnt <= 0 Then qnt = 1

        ' �����������/������ ��� ��� ��� ������
        Dim fpa As Decimal = 0D
        Try
            fpa = frmCustomers.GetPercentFromDrug(apCode)
        Catch
            fpa = 0D
        End Try

        ' ������� �������� ���� ���� (��������� + �����)
        Dim fullName As String = (baseName & " " & morfi).Trim()

        ' FromTo: 0 = ������, 1 = ������
        Dim fromTo As Integer = If(ExchangesGivenOrTaken = "given", 0, 1)

        ' ����� �������� �������� ���� ������ Exchanges
        frmCustomers.AddExchangeDirect(fullName, apCode, unitXondr, qnt, fpa, fromTo)

        ' ������ ������������ ��� ����� label
        lblChooseParadrugFromCatalog_info.Text =
        If(ExchangesGivenOrTaken = "given",
           "Το προϊόν προστέθηκε στα δοθέντα",
           "Το προϊόν προστέθηκε στα ληφθέντα")
        lblChooseParadrugFromCatalog_info.Visible = True  ' �� control ������� ��� designer ����� ��� ������
        ' (��. frmChooseParadrugFromCatalog.designer) :contentReference[oaicite:3]{index=3}

        ' �������� ������ ��� ��������� ���� ������
        frmCustomers.Enabled = True
        'Me.Close()

        ' �����������: ������� ��� ������� 
        txtSearchParaDrugsByName.Clear()
        txtQuantity.Text = "1"
        txtSearchParaDrugsByName.Select()
    End Sub


    ' ����� ���� �� ������ ����� > �������� ���� ���������
    Private Sub dgvMorfes_CellDoubleClick(sender As Object, e As DataGridViewCellEventArgs) _
    Handles dgvMorfes.CellDoubleClick

        ' ������� header / ������ ������
        If e.RowIndex < 0 OrElse dgvMorfes.Rows.Count = 0 Then Return

        ' ��������� ��� � ������ ����� ���������� (FullRowSelect)
        If Not dgvMorfes.Rows(e.RowIndex).Selected Then
            dgvMorfes.ClearSelection()
            dgvMorfes.Rows(e.RowIndex).Selected = True
        End If

        AddToExchangesDrugFromBarcode()
    End Sub


    Private Sub frmChooseParadrugFromCatalog_FormClosed(sender As Object, e As FormClosedEventArgs) Handles Me.FormClosed
        ' ������� ��� ������� form ��� ����������� ��� ������
        frmCustomers.Enabled = True
        frmCustomers.DisplayFPAPerCurrentIntervall()
    End Sub

    Private Sub dgvParaDrugs_CellClick(sender As Object, e As DataGridViewCellEventArgs) Handles dgvParaDrugs.CellClick
        GetMorfesList("name")
    End Sub


    Private Sub rbByName_CheckedChanged(sender As Object, e As EventArgs) Handles rbByName.CheckedChanged
        If _loadingChooseFromCatalog = False Then
            _resolvedDrugQrApId = 0
            If rbByName.Checked = True Then
                txtSearchParaDrugsByName.Focus()
                txtSearchParaDrugsByName.Width = 177
                btnSearchByName.Visible = True
            Else
                txtSearchParaDrugsByName.Width = 206
                btnSearchByName.Visible = False
            End If
        End If
    End Sub

    Private Sub rbByBarcode_CheckedChanged(sender As Object, e As EventArgs) Handles rbByBarcode.CheckedChanged
        If _loadingChooseFromCatalog = False Then
            _resolvedDrugQrApId = 0
            txtSearchParaDrugsByName.Focus()
            barcodeType = "barcode"
            If txtSearchParaDrugsByName.Text <> "" Then
                GetParaDrugsList(barcodeType)
            Else
                dgvParaDrugs.DataSource = Nothing
                dgvMorfes.DataSource = Nothing
            End If

        End If

    End Sub

    Private Sub RbByQRcode_CheckedChanged(sender As Object, e As EventArgs) Handles rbByQRcode.CheckedChanged
        If _loadingChooseFromCatalog = False Then
            txtSearchParaDrugsByName.Focus()
            GetParaDrugsList("qrcode")
        End If
    End Sub

    Private Sub txtQuantity_Click(sender As Object, e As EventArgs) Handles txtQuantity.Click
        txtQuantity.Focus()
        txtQuantity.SelectionStart = 0
        txtQuantity.SelectionLength = txtQuantity.TextLength
    End Sub


    Private Sub btnSearchByName_Click(sender As Object, e As EventArgs) Handles btnSearchByName.Click
        Dim found, foundM As Integer
        found = GetParaDrugsList("name") ' ����� �������� & ������������
        If found > 0 Then
            foundM = GetMorfesList("name") ' ����� ������
            If found = 1 And foundM = 1 Then
                tmrParadrugs.Enabled = True
            End If
        End If

        txtSearchParaDrugsByName.SelectAll()
        txtSearchParaDrugsByName.Focus()

        _loadingChooseFromCatalog = False

    End Sub


    Private Sub tmrParadrugs_Tick(sender As Object, e As EventArgs) Handles tmrParadrugs.Tick
        'If Len(txtSearchParaDrugsByName.Text) > 10 And dgvMorfes.Rows.Count = 1 Then
        If barcodeType <> "name" Then
            AddToExchangesDrugFromBarcode()
        End If
        tmrParadrugs.Enabled = False
    End Sub


    Private Sub Button1_Click(sender As Object, e As EventArgs)
        AddToExchangesDrugFromBarcode()
    End Sub

    ' �������� ���� �������� ��� �� scan ������������
    Private Sub ProcessScannedInput(ByVal input As String)
        _loadingChooseFromCatalog = True

        Dim found As Integer, foundM As Integer, qr As String, id As Integer
        barcodeType = ""
        _resolvedDrugQrApId = 0

        If String.IsNullOrWhiteSpace(input) Then
            _loadingChooseFromCatalog = False
            Exit Sub
        End If

        ' 0) Barcode που υπάρχει στις δικές μας καταχωρήσεις του «Τιμές & Λήξεις»:
        '    προτεραιότητα έναντι του Pharmakon (όνομα + χονδρική από εκεί).
        Dim custom As CustomParadrugInfo = LookupCustomParadrugByBarcode(input)
        If custom IsNot Nothing AndAlso custom.Xondr.HasValue Then
            AddCustomParadrugToExchanges(custom)
            _loadingChooseFromCatalog = False
            Exit Sub
        End If

        ' 1)����� barcode;
        id = GetIDFromBarCode(input)
        If id > 0 Then
            barcodeType = "barcode"
            rbByBarcode.Checked = True
            rbByQRcode.Checked = False
            rbByName.Checked = False

        Else
            ' 2) ����� QRCode;
            qr = GetQRFromScannedCode(input)
            If Not String.IsNullOrEmpty(qr) Then
                txtSearchParaDrugsByName.Text = qr
                id = GetIDFromScannedQRCode(input)
                If id > 0 Then
                    _resolvedDrugQrApId = id
                    barcodeType = "qrcode"
                    rbByBarcode.Checked = False
                    rbByQRcode.Checked = True
                    rbByName.Checked = False
                Else
                    ClearDatagrids()
                    _loadingChooseFromCatalog = False
                    Exit Sub
                End If

            Else
                ' 3) ������, ����� (��� ������ ����������)
                If Not IsNumeric(input) Then
                    barcodeType = "name"
                    rbByBarcode.Checked = False
                    rbByQRcode.Checked = False
                    rbByName.Checked = True
                Else
                    ClearDatagrids()
                    _loadingChooseFromCatalog = False
                    Exit Sub
                End If
            End If
        End If

        ' �������� �� queries
        found = GetParaDrugsList(barcodeType)
        If found > 0 Then
            foundM = GetMorfesList(barcodeType)
            If found = 1 AndAlso foundM = 1 AndAlso barcodeType <> "name" Then
                tmrParadrugs.Enabled = True
            End If
        End If

        txtSearchParaDrugsByName.SelectAll()
        txtSearchParaDrugsByName.Focus()

        _loadingChooseFromCatalog = False
    End Sub


    Private Sub tmrTextboxEntry_Tick(sender As Object, e As EventArgs) Handles tmrTextboxEntry.Tick
        tmrTextboxEntry.Stop()
    End Sub


    Private lastKeyWasAlphaNumeric As Boolean = False

    Private Sub txtSearchParaDrugsByName_KeyDown(sender As Object, e As KeyEventArgs) Handles txtSearchParaDrugsByName.KeyDown
        lastKeyWasAlphaNumeric = IsAlphaNumericKey(e)

        If e.KeyCode = Keys.Enter OrElse e.KeyCode = Keys.Tab Then
            e.SuppressKeyPress = True ' ��� ����� ding/���������� focus
            tmrTextboxEntry.Stop()
            ProcessScannedInput(txtSearchParaDrugsByName.Text)
        End If
    End Sub


    Private Sub txtSearchParaDrugsByName_TextChanged(sender As Object, e As EventArgs) Handles txtSearchParaDrugsByName.TextChanged
        If _loadingChooseFromCatalog Then Exit Sub
        _resolvedDrugQrApId = 0

        If lastKeyWasAlphaNumeric Then
            rbByName.Checked = True
        End If

        If String.IsNullOrWhiteSpace(txtSearchParaDrugsByName.Text) Then
            tmrTextboxEntry.Stop()
            dgvParaDrugs.DataSource = Nothing
            dgvMorfes.DataSource = Nothing
        End If
    End Sub



    Private Sub dgvParaDrugs_SelectionChanged(sender As Object, e As EventArgs) Handles dgvParaDrugs.SelectionChanged
        If _loadingParaDrugsList = False Then
            GetMorfesList("name")
        End If
    End Sub

    Private Sub Button1_Click_1(sender As Object, e As EventArgs)
        MsgBox(Me.Location.X & " " & Me.Location.Y)
    End Sub

    Private Sub SetFormLocationForExchanges()
        Dim x, y As Integer
        x = frmCustomers.Location.X
        y = frmCustomers.Location.Y

        If ExchangesGivenOrTaken = "taken" Then
            Me.Location = New Point(x - 44, y - 12)
        ElseIf ExchangesGivenOrTaken = "given" Then
            Me.Location = New Point(x + 422, y - 12)
        End If
    End Sub

    Private Sub frmChooseParadrugFromCatalog_GotFocus(sender As Object, e As EventArgs) Handles Me.GotFocus
        SetFormLocationForExchanges()
    End Sub


    Private Sub frmChooseParadrugFromCatalog_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        SetFormLocationForExchanges()
        barcodeType = ""
        txtSearchParaDrugsByName.Text = ""
        txtSearchParaDrugsByName.Focus()
        txtSearchParaDrugsByName.Width = 177
        btnSearchByName.Visible = True
    End Sub

    Private Sub txtQuantity_TextChanged(sender As Object, e As EventArgs) Handles txtQuantity.TextChanged

    End Sub

    Private Sub ClearDatagrids()
        txtSearchParaDrugsByName.Text = ""
        txtSearchParaDrugsByName.Focus()
        barcodeType = ""
        dgvParaDrugs.DataSource = Nothing
        dgvMorfes.DataSource = Nothing
    End Sub
    Private Sub btnClearName_Click(sender As Object, e As EventArgs) Handles btnClearName.Click
        ClearDatagrids()

    End Sub

End Class

