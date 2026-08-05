Imports System
Imports System.Linq
Imports System.Threading.Tasks

Public Class ReassignEmployeeService

    Private ReadOnly _employeeRepository As IEmployeeRepository
    Private ReadOnly _validationService As HierarchyValidationService

    Public Sub New(
        employeeRepository As IEmployeeRepository,
        validationService As HierarchyValidationService
    )
        If employeeRepository Is Nothing Then
            Throw New ArgumentNullException(NameOf(employeeRepository))
        End If

        If validationService Is Nothing Then
            Throw New ArgumentNullException(NameOf(validationService))
        End If

        _employeeRepository = employeeRepository
        _validationService = validationService
    End Sub

    Public Async Function ReassignAsync(
        employeeId As Integer,
        newManagerId As Integer
    ) As Task

        Dim employees As IReadOnlyList(Of Employee) =
            Await _employeeRepository.GetEmployeesAsync()

        Dim validationError As String = String.Empty

        Dim isValid As Boolean =
            _validationService.ValidateReassignment(
                employeeId,
                newManagerId,
                employees,
                validationError
            )

        If Not isValid Then
            Throw New InvalidOperationException(validationError)
        End If

        Dim newManager As Employee =
            employees.FirstOrDefault(
                Function(employee)
                    Return employee.EmployeeId = newManagerId
                End Function
            )

        If newManager Is Nothing Then
            Throw New InvalidOperationException(
                $"Noul manager cu ID-ul {newManagerId} nu a fost găsit."
            )
        End If

        Await _employeeRepository.UpdateAssignmentAsync(
            employeeId:=employeeId,
            newManagerId:=newManager.EmployeeId,
            newDivisionId:=newManager.DivisionId,
            newDepartmentId:=newManager.DepartmentId
        )
    End Function

End Class