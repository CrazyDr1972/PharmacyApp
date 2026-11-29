Imports System.IO
Imports System.Net
Imports System.Reflection
Imports System.Runtime.Serialization.Json
Imports System.Text
Imports System.Xml
Imports System.Xml.Linq

''' <summary>
''' Αυτόματη ενημέρωση από GitHub Releases.
''' Στην εκκίνηση ρωτάει (στο παρασκήνιο) το τελευταίο Release του repo. Αν η έκδοσή του είναι
''' νεότερη από την GlobalVariables.Version, ρωτάει τον χρήστη και, αν συμφωνήσει, κατεβάζει
''' το Pharmacy.exe του Release, μετονομάζει το τρέχον σε Pharmacy.old.exe και επανεκκινεί.
''' </summary>
Public NotInheritable Class AutoUpdater

    Private Const RepoOwner As String = "CrazyDr1972"
    Private Const RepoName As String = "PharmacyApp"
    Private Const AssetName As String = "Pharmacy.exe"
    Private Const UserAgent As String = "PharmacyApp-Updater"

    Private Sub New()
    End Sub

    ''' <summary>Καλείται μία φορά από το Shown της κεντρικής φόρμας.</summary>
    Public Shared Sub CheckInBackground(owner As Form)
        CleanupOldExe()

        ' Όχι έλεγχος όταν τρέχει από το Visual Studio (dev PC)
        If Debugger.IsAttached Then Exit Sub

        Task.Run(Sub()
                     Dim info As ReleaseInfo = Nothing
                     Try
                         info = GetLatestRelease()
                     Catch
                         Return ' χωρίς internet / GitHub down → συνεχίζουμε σιωπηλά
                     End Try
                     If info Is Nothing Then Return
                     If Not IsNewer(info.Version, GlobalVariables.Version) Then Return

                     Try
                         owner.BeginInvoke(Sub() AskAndUpdate(owner, info))
                     Catch
                         ' η φόρμα έκλεισε στο μεταξύ
                     End Try
                 End Sub)
    End Sub

    ' ---------------------------------------------------------------------------------

    Private Class ReleaseInfo
        Public Version As String
        Public DownloadUrl As String
        Public Notes As String
    End Class

    Private Shared Function GetLatestRelease() As ReleaseInfo
        ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol Or SecurityProtocolType.Tls12

        Dim url = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest"
        Dim json As String
        Using wc As New WebClient()
            wc.Encoding = Encoding.UTF8
            wc.Headers(HttpRequestHeader.UserAgent) = UserAgent
            wc.Headers(HttpRequestHeader.Accept) = "application/vnd.github+json"
            json = wc.DownloadString(url)
        End Using

        ' JSON → XML (χωρίς εξωτερικές βιβλιοθήκες)
        Dim root As XElement
        Using reader = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(json), XmlDictionaryReaderQuotas.Max)
            root = XElement.Load(reader)
        End Using

        Dim tag = CStr(root.Element("tag_name"))
        If String.IsNullOrWhiteSpace(tag) Then Return Nothing

        Dim assetsEl = root.Element("assets")
        If assetsEl Is Nothing Then Return Nothing

        Dim dl As String = Nothing
        For Each a In assetsEl.Elements()
            If String.Equals(CStr(a.Element("name")), AssetName, StringComparison.OrdinalIgnoreCase) Then
                dl = CStr(a.Element("browser_download_url"))
                Exit For
            End If
        Next
        If String.IsNullOrWhiteSpace(dl) Then Return Nothing

        Return New ReleaseInfo With {.Version = tag.Trim(), .DownloadUrl = dl, .Notes = CStr(root.Element("body"))}
    End Function

    Private Shared Function ParseVersion(s As String) As Version
        If s Is Nothing Then Return Nothing
        Dim v As Version = Nothing
        If System.Version.TryParse(s.Trim().TrimStart("v"c, "V"c), v) Then Return v
        Return Nothing
    End Function

    Private Shared Function IsNewer(remote As String, local As String) As Boolean
        Dim r = ParseVersion(remote), l = ParseVersion(local)
        If r Is Nothing OrElse l Is Nothing Then Return False
        Return r > l
    End Function

    Private Shared Sub AskAndUpdate(owner As Form, info As ReleaseInfo)
        Dim msg As New StringBuilder()
        msg.AppendLine($"Υπάρχει νέα έκδοση του προγράμματος: {info.Version}")
        msg.AppendLine($"Τρέχουσα έκδοση: {GlobalVariables.Version}")
        If Not String.IsNullOrWhiteSpace(info.Notes) Then
            msg.AppendLine()
            msg.AppendLine(info.Notes.Trim())
        End If
        msg.AppendLine()
        msg.Append("Να γίνει ενημέρωση τώρα; Το πρόγραμμα θα κλείσει και θα ξανανοίξει.")

        If MessageBox.Show(owner, msg.ToString(), "Ενημέρωση προγράμματος",
                           MessageBoxButtons.YesNo, MessageBoxIcon.Information) <> DialogResult.Yes Then Exit Sub

        Dim exePath = Application.ExecutablePath
        Dim dir = Path.GetDirectoryName(exePath)
        Dim newPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) & ".new.exe")
        Dim oldPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(exePath) & ".old.exe")

        Dim prevCursor = owner.Cursor
        Try
            owner.Cursor = Cursors.WaitCursor

            ' 1) Κατέβασμα σε προσωρινό αρχείο
            If File.Exists(newPath) Then File.Delete(newPath)
            Using wc As New WebClient()
                wc.Headers(HttpRequestHeader.UserAgent) = UserAgent
                wc.DownloadFile(info.DownloadUrl, newPath)
            End Using

            ' 2) Έλεγχος ότι είναι έγκυρο .NET exe (όχι μισό/χαλασμένο αρχείο)
            AssemblyName.GetAssemblyName(newPath)

            ' 3) Αντικατάσταση: το exe που τρέχει δεν σβήνεται, αλλά μετονομάζεται
            If File.Exists(oldPath) Then File.Delete(oldPath)
            File.Move(exePath, oldPath)
            Try
                File.Move(newPath, exePath)
            Catch
                File.Move(oldPath, exePath) ' επαναφορά
                Throw
            End Try
        Catch ex As UnauthorizedAccessException
            owner.Cursor = prevCursor
            TryDelete(newPath)
            MessageBox.Show(owner, "Δεν υπάρχει δικαίωμα εγγραφής στον φάκελο του προγράμματος:" & vbCrLf & dir & vbCrLf & vbCrLf &
                            "Η ενημέρωση ακυρώθηκε.", "Ενημέρωση προγράμματος", MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        Catch ex As Exception
            owner.Cursor = prevCursor
            TryDelete(newPath)
            MessageBox.Show(owner, "Η ενημέρωση απέτυχε:" & vbCrLf & ex.Message & vbCrLf & vbCrLf &
                            "Το πρόγραμμα συνεχίζει με την τρέχουσα έκδοση.", "Ενημέρωση προγράμματος",
                            MessageBoxButtons.OK, MessageBoxIcon.Warning)
            Exit Sub
        End Try

        owner.Cursor = prevCursor
        ' 4) Επανεκκίνηση με το νέο exe
        Application.Restart()
    End Sub

    ''' <summary>Σβήνει το Pharmacy.old.exe της προηγούμενης ενημέρωσης (αν δεν είναι πια σε χρήση).</summary>
    Private Shared Sub CleanupOldExe()
        Try
            Dim exePath = Application.ExecutablePath
            Dim dir = Path.GetDirectoryName(exePath)
            Dim baseName = Path.GetFileNameWithoutExtension(exePath)
            TryDelete(Path.Combine(dir, baseName & ".new.exe"))
            ' Το .old το κρατάμε ως αντίγραφο ασφαλείας μέχρι την επόμενη ενημέρωση.
        Catch
        End Try
    End Sub

    Private Shared Sub TryDelete(p As String)
        Try
            If File.Exists(p) Then File.Delete(p)
        Catch
        End Try
    End Sub

End Class
