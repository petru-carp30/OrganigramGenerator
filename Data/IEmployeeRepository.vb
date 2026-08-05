Imports System.Collections.Generic
Imports System.Threading.Tasks

Public Interface IEmployeeRepository

    Function GetEmployeesAsync() _
        As Task(Of IReadOnlyList(Of Employee))

    Function UpdateAssignmentAsync(
        employeeId As Integer,
        newManagerId As Integer?,
        newDivisionId As Integer?,
        newDepartmentId As Integer
    ) As Task

End Interface