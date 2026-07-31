Imports System.Collections.Generic
Imports System.IO
Imports System.Windows
Imports ClosedXML.Excel
Imports ExcelDataReader

Public Class ExcelMockModule

    Public Function ExtractOrgChartData(excelFilePath As String) As List(Of Employee)
        Dim employeeList As New List(Of Employee)()

        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance)

        Using stream = File.Open(excelFilePath, FileMode.Open, FileAccess.Read)
            Using reader = ExcelReaderFactory.CreateReader(stream)

                While reader.Read()
                    Try
                        Dim emp As New Employee()

                        emp.EmployeeId = Convert.ToInt32(reader.GetValue(0))

                        ' --- MODIFICARE: Curățarea numelui de spații duble (ex: când lipsește Middle Name) ---
                        Dim rawName As String = reader.GetValue(1)?.ToString()
                        If Not String.IsNullOrEmpty(rawName) Then
                            emp.FullName = rawName.Replace("  ", " ").Trim()
                        Else
                            emp.FullName = ""
                        End If

                        emp.DivisionId = GetNullableInt(reader.GetValue(2))
                        ' --- MODIFICARE: Dublăm '&' ca WPF-ul să nu îl confunde cu un shortcut (mnemonic) ---
                        emp.DivisionName = reader.GetValue(3)?.ToString()?.Replace("&", "&&")
                        emp.DepartmentId = Convert.ToInt32(reader.GetValue(4))
                        emp.DepartmentName = reader.GetValue(5)?.ToString()?.Replace("&", "&&")
                        emp.PhotoId = GetNullableInt(reader.GetValue(6))
                        emp.ManagerId = GetNullableInt(reader.GetValue(7))
                        emp.RoleId = GetNullableInt(reader.GetValue(8))

                        ' Păstrăm rolul original intact
                        emp.RoleNameEN = reader.GetValue(9)?.ToString()

                        ' --- NOILE COLOANE DIN EXCEL ---
                        ' NOTĂ: Am presupus că ai pus OrgChartMode în locul vechii coloane 12 
                        ' și ai adăugat CardColorHex pe coloana 13 (litera N).
                        ' Dacă le-ai pus în altă parte, te rog să modifici numerele "12" și "13" de mai jos.

                        Dim modeVal = GetNullableInt(reader.GetValue(10))
                        emp.OrgChartMode = If(modeVal.HasValue, modeVal.Value, 1) ' Default la 1 dacă e gol

                        emp.CardColorHex = reader.GetValue(11)?.ToString()

                        employeeList.Add(emp)

                    Catch ex As Exception
                        ' Ignorăm rândurile goale sau erorile de conversie (ex: header-ul tabelului)
                    End Try
                End While
            End Using
        End Using

        Return employeeList
    End Function

    ' --- FUNCȚIE NOUĂ: Salvarea modificărilor direct în Excel ---
    Public Sub UpdateEmployeeInExcel(excelFilePath As String, empId As Integer, newManagerId As Integer, newDiv As String, newDep As String)
        Try
            ' Deschidem fișierul Excel pentru editare
            Using wb As New XLWorkbook(excelFilePath)
                Dim ws = wb.Worksheet(1) ' Selectăm prima foaie (Sheet1)
                Dim randuri = ws.RowsUsed()

                ' Trecem prin fiecare rând, sărind peste capul de tabel (primul rând)
                For Each rand In randuri.Skip(1)
                    ' Citim valoarea din prima coloană (A) care este EmployeeId
                    Dim idCell As Integer
                    If Integer.TryParse(rand.Cell(1).GetString(), idCell) AndAlso idCell = empId Then

                        ' Am găsit angajatul! Suprascriem datele pe coloanele corecte:
                        ' Coloana 4 (D) = DivisionName
                        rand.Cell(4).Value = newDiv

                        ' Coloana 6 (F) = DepartmentName
                        rand.Cell(6).Value = newDep

                        ' Coloana 8 (H) = ManagerId
                        rand.Cell(8).Value = newManagerId

                        Exit For ' Ne oprim, am făcut modificarea
                    End If
                Next

                ' Salvăm fizic fișierul
                wb.Save()
            End Using
        Catch ex As Exception
            MessageBox.Show("Eroare la salvarea în Excel. Asigură-te că fișierul nu este deschis de tine! " & ex.Message, "Eroare Salvare", MessageBoxButton.OK, MessageBoxImage.Error)
        End Try
    End Sub

    Private Function GetNullableInt(val As Object) As Integer?
        If val Is Nothing OrElse IsDBNull(val) OrElse String.IsNullOrWhiteSpace(val.ToString()) Then Return Nothing
        Dim parsedResult As Integer
        If Integer.TryParse(Convert.ToDouble(val).ToString(), parsedResult) Then Return parsedResult
        Return Nothing
    End Function
End Class