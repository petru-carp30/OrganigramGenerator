' File: DataOrganizationModule.vb
Imports System.Collections.Generic
Imports System.Linq

Public Class OrganizationChartService
    Private configEngine As New ConfigurationEngine()

    ' --- METODE GENERARE ARBORE SI REGULI AFISARE ---

    Public Function ConstruiesteArboreNoduri(flatList As List(Of Employee)) As List(Of OrgChartNode)
        Dim dict As New Dictionary(Of Integer, OrgChartNode)
        Dim roots As New List(Of OrgChartNode)
        Dim assigned As New HashSet(Of Integer)

        For Each emp In flatList
            If emp.OrgChartMode <> -1 Then
                dict.Add(emp.EmployeeId, New OrgChartNode With {.EmployeeData = emp})
            End If
        Next

        For Each node In dict.Values
            Dim mId = node.EmployeeData.ManagerId
            If mId.HasValue AndAlso dict.ContainsKey(mId.Value) Then
                dict(mId.Value).Subordinates.Add(node)
                assigned.Add(node.EmployeeData.EmployeeId)
            End If
        Next

        Dim departamentManagers As New Dictionary(Of String, OrgChartNode)
        For Each node In dict.Values
            Dim emp = node.EmployeeData
            Dim rol = If(emp.RoleNameEN, "").ToUpper()
            Dim isManager = rol.Contains("MANAGER") OrElse rol.Contains("HEAD") OrElse rol.Contains("CHIEF") OrElse rol.Contains("SUPERVISOR") OrElse node.Subordinates.Count > 0

            Dim cheieDep = $"{emp.DivisionName}|{emp.DepartmentName}"
            If isManager AndAlso Not departamentManagers.ContainsKey(cheieDep) Then
                departamentManagers.Add(cheieDep, node)
            End If
        Next

        For Each node In dict.Values
            Dim emp = node.EmployeeData
            Dim nuAreManagerDirect As Boolean =
            Not emp.ManagerId.HasValue OrElse emp.ManagerId.Value = -1

            If nuAreManagerDirect Then
                ' O persoană fără manager devine rădăcină numai dacă
                ' există persoane care îl au drept manager direct.
                If node.Subordinates.Count > 0 Then
                    roots.Add(node)
                End If

                ' Marcăm și vizitatorii ca procesați, pentru a nu fi
                ' atașați ulterior automat unui manager de departament.
                assigned.Add(emp.EmployeeId)
                Continue For
            End If

            If Not assigned.Contains(emp.EmployeeId) Then
                Dim cheieDep = $"{emp.DivisionName}|{emp.DepartmentName}"
                If departamentManagers.ContainsKey(cheieDep) AndAlso departamentManagers(cheieDep).EmployeeData.EmployeeId <> emp.EmployeeId Then
                    departamentManagers(cheieDep).Subordinates.Add(node)
                    assigned.Add(emp.EmployeeId)
                Else
                    roots.Add(node)
                    assigned.Add(emp.EmployeeId)
                End If
            End If
        Next

        For Each root In roots
            ProceseazaRegulaAfisare(root)
        Next

        Return roots
    End Function

    Public Sub ProceseazaRegulaAfisare(parentNode As OrgChartNode)
        Dim noduriDePastrat As New List(Of OrgChartNode)
        Dim grupuriAscunse As New Dictionary(Of String, Integer)

        Dim parentDiv = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.DivisionName, "CONSTRUCTION DIVISION")
        Dim parentDep = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.DepartmentName, "")

        Dim idManager = If(parentNode.EmployeeData IsNot Nothing, parentNode.EmployeeData.EmployeeId, 0)

        For Each child In parentNode.Subordinates
            If child.EmployeeData IsNot Nothing AndAlso child.EmployeeData.OrgChartMode = 0 Then
                Dim toateDatele = $"{child.EmployeeData.RoleNameEN} {child.EmployeeData.DepartmentName} {child.EmployeeData.FullName}".ToUpper()
                Dim titluGrup As String = "WORKERS"

                If toateDatele.Contains("CLEAN") Then
                    titluGrup = "CLEANING DEPT."
                ElseIf toateDatele.Contains("UNSKILLED") Then
                    titluGrup = "UNSKILLED WORKERS"
                ElseIf toateDatele.Contains("SKILLED") OrElse toateDatele.Contains("WELDER") OrElse toateDatele.Contains("PLUMBER") OrElse toateDatele.Contains("MECHANIC") Then
                    titluGrup = "SKILLED WORKERS"
                ElseIf Not String.IsNullOrEmpty(child.EmployeeData.DepartmentName) Then
                    titluGrup = child.EmployeeData.DepartmentName.ToUpper() & " WORKERS"
                End If

                If grupuriAscunse.ContainsKey(titluGrup) Then
                    grupuriAscunse(titluGrup) += 1
                Else
                    grupuriAscunse.Add(titluGrup, 1)
                End If
            Else
                ProceseazaRegulaAfisare(child)
                noduriDePastrat.Add(child)
            End If
        Next

        Dim idGrupFictiv As Integer = -1000

        For Each kvp In grupuriAscunse
            Dim groupEmp As New Employee With {
                .DivisionName = parentDiv,
                .DepartmentName = parentDep,
                .RoleNameEN = kvp.Key,
                .EmployeeId = idGrupFictiv,
                .ManagerId = idManager
            }
            idGrupFictiv -= 1

            noduriDePastrat.Add(New OrgChartNode With {
                .IsGroup = True,
                .PeopleCount = kvp.Value,
                .GroupTitle = kvp.Key,
                .EmployeeData = groupEmp
            })
        Next

        parentNode.Subordinates = noduriDePastrat
    End Sub
End Class