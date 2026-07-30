Imports System.IO
Imports ExcelDataReader
Imports System.Collections.Generic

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
                        emp.FullName = reader.GetValue(1)?.ToString()
                        emp.DivisionId = GetNullableInt(reader.GetValue(2))
                        emp.DivisionName = reader.GetValue(3)?.ToString()
                        emp.DepartmentId = Convert.ToInt32(reader.GetValue(4))
                        emp.DepartmentName = reader.GetValue(5)?.ToString()
                        emp.PhotoId = GetNullableInt(reader.GetValue(6))
                        emp.ManagerId = GetNullableInt(reader.GetValue(7))
                        emp.RoleId = GetNullableInt(reader.GetValue(8))

                        ' Aici este magia ta cu 0 și 1 din coloana M
                        emp.ApareInOrganigrama = GetNullableInt(reader.GetValue(12))

                        ' PĂSTRĂM ROLUL ORIGINAL (fără să îl mai suprascriem!)
                        emp.RoleNameEN = reader.GetValue(9)?.ToString()

                        employeeList.Add(emp)

                    Catch ex As Exception
                    End Try
                End While
            End Using
        End Using

        Return employeeList
    End Function

    Private Function GetNullableInt(val As Object) As Integer?
        If val Is Nothing OrElse IsDBNull(val) OrElse String.IsNullOrWhiteSpace(val.ToString()) Then Return Nothing
        Dim parsedResult As Integer
        If Integer.TryParse(Convert.ToDouble(val).ToString(), parsedResult) Then Return parsedResult
        Return Nothing
    End Function
End Class