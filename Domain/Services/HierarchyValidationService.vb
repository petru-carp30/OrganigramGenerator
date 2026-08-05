Imports System
Imports System.Collections.Generic
Imports System.Linq

Public Class HierarchyValidationService

    Public Function ValidateReassignment(
        employeeId As Integer,
        newManagerId As Integer?,
        employees As IReadOnlyCollection(Of Employee),
        ByRef errorMessage As String
    ) As Boolean

        errorMessage = String.Empty

        If employees Is Nothing Then
            errorMessage = "Lista angajaților nu este disponibilă."
            Return False
        End If

        Dim duplicateGroup = employees.
            GroupBy(Function(employee) employee.EmployeeId).
            FirstOrDefault(Function(group) group.Count() > 1)

        If duplicateGroup IsNot Nothing Then
            errorMessage =
                $"ID-ul {duplicateGroup.Key} apare de mai multe ori în lista angajaților."
            Return False
        End If

        Dim employeesById As Dictionary(Of Integer, Employee) =
            employees.ToDictionary(
                Function(employee) employee.EmployeeId
            )

        Dim employeeToMove As Employee = Nothing

        If Not employeesById.TryGetValue(employeeId, employeeToMove) Then
            errorMessage =
                $"Angajatul cu ID-ul {employeeId} nu există."
            Return False
        End If

        ' Nothing sau -1 înseamnă că angajatul nu va avea manager direct.
        If Not newManagerId.HasValue OrElse newManagerId.Value = -1 Then
            Return True
        End If

        ' Cardurile fictive de grup au ID-uri negative, de exemplu -1000.
        If newManagerId.Value < 0 Then
            errorMessage =
                "Un angajat nu poate fi mutat sub un card fictiv de grup."
            Return False
        End If

        If employeeId = newManagerId.Value Then
            errorMessage =
                "Un angajat nu poate fi propriul său manager."
            Return False
        End If

        Dim newManager As Employee = Nothing

        If Not employeesById.TryGetValue(
            newManagerId.Value,
            newManager
        ) Then

            errorMessage =
                $"Noul manager cu ID-ul {newManagerId.Value} nu există."
            Return False
        End If

        ' Urmărim lanțul de manageri pornind de la noul manager.
        ' Dacă ajungem la angajatul mutat, schimbarea ar produce un ciclu.
        Dim visitedIds As New HashSet(Of Integer)()
        Dim currentEmployee As Employee = newManager

        While currentEmployee IsNot Nothing

            If currentEmployee.EmployeeId = employeeId Then
                errorMessage =
                    "Mutarea nu este permisă deoarece noul manager este " &
                    "un subaltern al angajatului mutat."
                Return False
            End If

            If Not visitedIds.Add(currentEmployee.EmployeeId) Then
                errorMessage =
                    "Ierarhia existentă conține deja un ciclu în lanțul noului manager."
                Return False
            End If

            Dim currentManagerId As Integer? =
                currentEmployee.ManagerId

            If Not currentManagerId.HasValue OrElse
               currentManagerId.Value = -1 Then

                Exit While
            End If

            Dim nextManager As Employee = Nothing

            If Not employeesById.TryGetValue(
                currentManagerId.Value,
                nextManager
            ) Then

                errorMessage =
                    $"Managerul cu ID-ul {currentManagerId.Value}, indicat de " &
                    $"{currentEmployee.FullName}, nu există în lista angajaților."

                Return False
            End If

            currentEmployee = nextManager
        End While

        Return True
    End Function

    Public Function ValidateHierarchy(employees As IReadOnlyCollection(Of Employee), ByRef errors As List(Of String)) As Boolean
        errors = New List(Of String)()

        If employees Is Nothing Then
            errors.Add("Lista angajaților nu este disponibilă.")
            Return False
        End If

        If employees.Any(Function(employee) employee Is Nothing) Then
            errors.Add("Lista angajaților conține cel puțin o înregistrare fără date.")
            Return False
        End If

        Dim duplicateGroups = employees.GroupBy(Function(employee) employee.EmployeeId).Where(Function(group) group.Count() > 1)

        For Each duplicateGroup In duplicateGroups
            errors.Add($"ID-ul {duplicateGroup.Key} apare de mai multe ori în lista angajaților.")
        Next

        Dim employeesById As Dictionary(Of Integer, Employee) = employees.GroupBy(Function(employee) employee.EmployeeId).ToDictionary(Function(group) group.Key, Function(group) group.First())

        For Each employee In employees
            If Not employee.ManagerId.HasValue OrElse employee.ManagerId.Value = -1 Then
                Continue For
            End If

            Dim managerId As Integer = employee.ManagerId.Value

            If managerId < 0 Then
                errors.Add($"{employee.FullName} are un ManagerId negativ nepermis: {managerId}.")
                Continue For
            End If

            If managerId = employee.EmployeeId Then
                errors.Add($"{employee.FullName} (ID {employee.EmployeeId}) este propriul său manager.")
                Continue For
            End If

            If Not employeesById.ContainsKey(managerId) Then
                errors.Add($"Managerul cu ID-ul {managerId}, indicat de {employee.FullName}, nu există în lista angajaților.")
            End If
        Next

        Dim reportedCycleIds As New HashSet(Of Integer)()

        For Each employee In employees
            Dim chain As New List(Of Integer)()
            Dim positionsInChain As New Dictionary(Of Integer, Integer)()
            Dim currentId As Integer = employee.EmployeeId

            While employeesById.ContainsKey(currentId)
                If positionsInChain.ContainsKey(currentId) Then
                    Dim cycleIds As List(Of Integer) = chain.Skip(positionsInChain(currentId)).ToList()

                    If Not cycleIds.Any(Function(id) reportedCycleIds.Contains(id)) Then
                        errors.Add($"A fost detectat un ciclu în ierarhie: {String.Join(" -> ", cycleIds)} -> {currentId}.")
                        reportedCycleIds.UnionWith(cycleIds)
                    End If

                    Exit While
                End If

                positionsInChain.Add(currentId, chain.Count)
                chain.Add(currentId)

                Dim currentEmployee As Employee = employeesById(currentId)
                Dim currentManagerId As Integer? = currentEmployee.ManagerId

                If Not currentManagerId.HasValue OrElse currentManagerId.Value = -1 Then
                    Exit While
                End If

                If currentManagerId.Value = currentEmployee.EmployeeId Then
                    Exit While
                End If

                If currentManagerId.Value < 0 OrElse Not employeesById.ContainsKey(currentManagerId.Value) Then
                    Exit While
                End If

                currentId = currentManagerId.Value
            End While
        Next

        Dim realRoots As List(Of Employee) = employees.Where(Function(employee) (Not employee.ManagerId.HasValue OrElse employee.ManagerId.Value = -1) AndAlso employees.Any(Function(candidate) candidate.ManagerId.HasValue AndAlso candidate.ManagerId.Value = employee.EmployeeId)).ToList()

        If realRoots.Count > 1 Then
            Dim rootDescriptions = realRoots.Select(Function(root) $"{root.FullName} (ID {root.EmployeeId})")
            errors.Add($"Ierarhia conține mai multe rădăcini reale: {String.Join(", ", rootDescriptions)}.")
        End If

        Return errors.Count = 0
    End Function

End Class