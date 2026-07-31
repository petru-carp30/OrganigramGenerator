' File: Employee.vb
Public Class Employee
    Public Property EmployeeId As Integer
    Public Property FullName As String
    Public Property DivisionId As Integer?
    Public Property DivisionName As String
    Public Property DepartmentId As Integer
    Public Property DepartmentName As String
    Public Property PhotoId As Integer?
    Public Property ManagerId As Integer?
    Public Property RoleId As Integer?
    Public Property RoleNameEN As String

    ' Properties calculated directly from SQL Server
    Public Property HierarchyLevel As Integer
    Public Property NeedsGrouping As Boolean
    Public Property OrgChartMode As Integer ' -1 = Ignorat, 0 = Grup, 1 = Card Individual
    Public Property CardColorHex As String

    Public Property ApareInOrganigrama As Integer
End Class