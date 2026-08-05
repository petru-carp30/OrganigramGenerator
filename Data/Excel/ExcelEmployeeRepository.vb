Imports System
Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Text.RegularExpressions
Imports System.Threading.Tasks
Imports ClosedXML.Excel
Imports ExcelDataReader

Public Class ExcelEmployeeRepository
    Implements IEmployeeRepository

    Private ReadOnly _excelFilePath As String

    Public Sub New(excelFilePath As String)
        If String.IsNullOrWhiteSpace(excelFilePath) Then
            Throw New ArgumentException(
                "Calea fișierului Excel nu poate fi goală.",
                NameOf(excelFilePath)
            )
        End If

        _excelFilePath = excelFilePath
    End Sub

    Public Async Function GetEmployeesAsync() _
        As Task(Of IReadOnlyList(Of Employee)) _
        Implements IEmployeeRepository.GetEmployeesAsync

        Return Await Task.Run(
            Function() As IReadOnlyList(Of Employee)
                Return ReadEmployeesFromExcel()
            End Function
        )
    End Function

    Public Async Function UpdateAssignmentAsync(
        employeeId As Integer,
        newManagerId As Integer?,
        newDivisionId As Integer?,
        newDepartmentId As Integer
    ) As Task Implements IEmployeeRepository.UpdateAssignmentAsync

        Await Task.Run(
            Sub()
                UpdateAssignmentInExcel(
                    employeeId,
                    newManagerId,
                    newDivisionId,
                    newDepartmentId
                )
            End Sub
        )
    End Function

    Private Function ReadEmployeesFromExcel() As List(Of Employee)
        If Not File.Exists(_excelFilePath) Then
            Throw New FileNotFoundException(
                "Fișierul Excel nu a fost găsit.",
                _excelFilePath
            )
        End If

        Dim employeeList As New List(Of Employee)()

        System.Text.Encoding.RegisterProvider(
            System.Text.CodePagesEncodingProvider.Instance
        )

        Using stream As FileStream = File.Open(
            _excelFilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read
        )
            Using reader As IExcelDataReader =
                ExcelReaderFactory.CreateReader(stream)

                While reader.Read()
                    Dim employeeId = GetNullableInt(
                        GetCellValue(reader, 0)
                    )

                    ' Ignoră header-ul și rândurile goale.
                    If Not employeeId.HasValue Then
                        Continue While
                    End If

                    Dim departmentId = GetNullableInt(
                        GetCellValue(reader, 4)
                    )

                    ' DepartmentId este obligatoriu în modelul actual.
                    If Not departmentId.HasValue Then
                        Continue While
                    End If

                    Dim rawName As String =
                        GetCellText(reader, 1)

                    Dim employee As New Employee() With {
                        .EmployeeId = employeeId.Value,
                        .FullName = NormalizeName(rawName),
                        .DivisionId = GetNullableInt(
                            GetCellValue(reader, 2)
                        ),
                        .DivisionName = GetCellText(reader, 3),
                        .DepartmentId = departmentId.Value,
                        .DepartmentName = GetCellText(reader, 5),
                        .PhotoId = GetNullableInt(
                            GetCellValue(reader, 6)
                        ),
                        .ManagerId = GetNullableInt(
                            GetCellValue(reader, 7)
                        ),
                        .RoleId = GetNullableInt(
                            GetCellValue(reader, 8)
                        ),
                        .RoleNameEN = GetCellText(reader, 9),
                        .CardColorHex = GetCellText(reader, 11)
                    }

                    Dim modeValue = GetNullableInt(
                        GetCellValue(reader, 10)
                    )

                    employee.OrgChartMode =
                        If(modeValue.HasValue, modeValue.Value, 1)

                    employeeList.Add(employee)
                End While
            End Using
        End Using

        Return employeeList
    End Function

    Private Sub UpdateAssignmentInExcel(
        employeeId As Integer,
        newManagerId As Integer?,
        newDivisionId As Integer?,
        newDepartmentId As Integer
    )
        If Not File.Exists(_excelFilePath) Then
            Throw New FileNotFoundException(
                "Fișierul Excel nu a fost găsit.",
                _excelFilePath
            )
        End If

        Using workbook As New XLWorkbook(_excelFilePath)
            Dim worksheet As IXLWorksheet = workbook.Worksheet(1)

            Dim newDivisionName As String = Nothing

            If newDivisionId.HasValue Then
                newDivisionName = FindNameForId(
                    worksheet,
                    idColumn:=3,
                    nameColumn:=4,
                    searchedId:=newDivisionId.Value
                )

                If newDivisionName Is Nothing Then
                    Throw New InvalidDataException(
                        $"Divizia cu ID-ul {newDivisionId.Value} nu există în Excel."
                    )
                End If
            End If

            Dim newDepartmentName As String = FindNameForId(
                worksheet,
                idColumn:=5,
                nameColumn:=6,
                searchedId:=newDepartmentId
            )

            If newDepartmentName Is Nothing Then
                Throw New InvalidDataException(
                    $"Departamentul cu ID-ul {newDepartmentId} nu există în Excel."
                )
            End If

            Dim employeeFound As Boolean = False

            For Each row As IXLRow In worksheet.RowsUsed()
                Dim currentEmployeeId As Integer

                If Integer.TryParse(
                    row.Cell(1).GetString(),
                    currentEmployeeId
                ) AndAlso currentEmployeeId = employeeId Then

                    ' C și D: ID-ul și numele diviziei.
                    If newDivisionId.HasValue Then
                        row.Cell(3).Value = newDivisionId.Value
                        row.Cell(4).Value = newDivisionName
                    Else
                        row.Cell(3).Clear()
                        row.Cell(4).Clear()
                    End If

                    ' E și F: ID-ul și numele departamentului.
                    row.Cell(5).Value = newDepartmentId
                    row.Cell(6).Value = newDepartmentName

                    ' H: ID-ul managerului.
                    If newManagerId.HasValue Then
                        row.Cell(8).Value = newManagerId.Value
                    Else
                        row.Cell(8).Value = -1
                    End If

                    employeeFound = True
                    Exit For
                End If
            Next

            If Not employeeFound Then
                Throw New KeyNotFoundException(
                    $"Angajatul cu ID-ul {employeeId} nu există în Excel."
                )
            End If

            workbook.Save()
        End Using
    End Sub

    Private Function FindNameForId(
        worksheet As IXLWorksheet,
        idColumn As Integer,
        nameColumn As Integer,
        searchedId As Integer
    ) As String

        For Each row As IXLRow In worksheet.RowsUsed()
            Dim currentId As Integer

            If Integer.TryParse(
                row.Cell(idColumn).GetString(),
                currentId
            ) AndAlso currentId = searchedId Then

                Return row.Cell(nameColumn).GetString()
            End If
        Next

        Return Nothing
    End Function

    Private Function GetCellValue(
        reader As IExcelDataReader,
        columnIndex As Integer
    ) As Object

        If columnIndex < 0 OrElse columnIndex >= reader.FieldCount Then
            Return Nothing
        End If

        Return reader.GetValue(columnIndex)
    End Function

    Private Function GetCellText(
        reader As IExcelDataReader,
        columnIndex As Integer
    ) As String

        Dim value As Object = GetCellValue(reader, columnIndex)

        If value Is Nothing OrElse IsDBNull(value) Then
            Return String.Empty
        End If

        Return value.ToString().Trim()
    End Function

    Private Function NormalizeName(rawName As String) As String
        If String.IsNullOrWhiteSpace(rawName) Then
            Return String.Empty
        End If

        Return Regex.Replace(rawName.Trim(), "\s+", " ")
    End Function

    Private Function GetNullableInt(value As Object) As Integer?
        If value Is Nothing OrElse
           IsDBNull(value) OrElse
           String.IsNullOrWhiteSpace(value.ToString()) Then

            Return Nothing
        End If

        Dim parsedValue As Integer

        If Integer.TryParse(value.ToString(), parsedValue) Then
            Return parsedValue
        End If

        Dim numericValue As Double

        If Double.TryParse(value.ToString(), numericValue) AndAlso
           numericValue = Math.Truncate(numericValue) AndAlso
           numericValue >= Integer.MinValue AndAlso
           numericValue <= Integer.MaxValue Then

            Return CInt(numericValue)
        End If

        Return Nothing
    End Function
End Class