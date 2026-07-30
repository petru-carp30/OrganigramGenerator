' File: DataOrganizationModule.vb
Imports System.Collections.Generic
Imports System.Linq

Public Class DataOrganizationModule
    Private configEngine As New ConfigurationEngine()

    Public Function BuildChartByDepartments(flatList As List(Of Employee)) As Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))

        Dim designStructure As New Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))
        Dim allNodes As New Dictionary(Of Integer, OrgChartNode)

        ' PASUL 1: Filtrăm și găsim Liderul (Site Managerul)
        For Each emp In flatList
            ' Ignorăm complet funcțiile ascunse
            If configEngine.GetRoleConfig(emp.RoleNameEN) = RoleCategory.Hidden Then Continue For

            ' Regula ta: Site Managerul are ManagerId = -1 (sau gol)
            If emp.ManagerId Is Nothing OrElse emp.ManagerId = -1 Then
                emp.DivisionName = "SITE MANAGEMENT"
                emp.DepartmentName = "SITE MANAGEMENT"
                emp.HierarchyLevel = 0 ' Nivel 0 (Suprem)
            Else
                ' Setăm un nivel temporar pentru restul
                emp.HierarchyLevel = 99
            End If

            allNodes.Add(emp.EmployeeId, New OrgChartNode With {.EmployeeData = emp})
        Next

        ' PASUL 2: Găsim managerii de departamente dinamic (pe baza subalternilor)
        Dim manageriDepartament As New HashSet(Of Integer)

        For Each node In allNodes.Values
            Dim emp = node.EmployeeData

            ' Dacă omul are un manager setat (și acel manager există în listă)
            If emp.ManagerId.HasValue AndAlso allNodes.ContainsKey(emp.ManagerId.Value) Then
                Dim manager = allNodes(emp.ManagerId.Value).EmployeeData

                ' Dacă managerul NU este Site Manager, înseamnă că e lider de departament
                If manager.HierarchyLevel <> 0 Then
                    manageriDepartament.Add(manager.EmployeeId)

                    ' OPȚIONAL: Forțăm managerul să apară în departamentul subalternilor săi 
                    ' (în caz că managerul nu are departamentul completat corect)
                    If String.IsNullOrEmpty(manager.DepartmentName) Then
                        manager.DivisionName = emp.DivisionName
                        manager.DepartmentName = emp.DepartmentName
                    End If
                End If
            End If
        Next

        ' PASUL 3: Distribuim oamenii pe Divizii și Departamente
        For Each node In allNodes.Values
            Dim emp = node.EmployeeData

            ' Calculăm nivelul final pentru cei care nu sunt Site Manager
            If emp.HierarchyLevel <> 0 Then
                If manageriDepartament.Contains(emp.EmployeeId) Then
                    emp.HierarchyLevel = 1 ' Este recunoscut ca Manager/Lider de departament
                Else
                    ' Nu e șef, aplicăm regulile pentru restul (Standalone, Inginer, Muncitor)
                    emp.HierarchyLevel = CInt(configEngine.GetRoleConfig(emp.RoleNameEN))
                End If
            End If

            ' Curățăm diviziile și departamentele goale
            Dim div = If(String.IsNullOrEmpty(emp.DivisionName), "ADMINISTRATIVE / SUPPORT", emp.DivisionName)
            Dim dep = If(String.IsNullOrEmpty(emp.DepartmentName), "GENERAL", emp.DepartmentName)

            If Not designStructure.ContainsKey(div) Then designStructure(div) = New Dictionary(Of String, List(Of OrgChartNode))()
            If Not designStructure(div).ContainsKey(dep) Then designStructure(div)(dep) = New List(Of OrgChartNode)()

            designStructure(div)(dep).Add(node)
        Next

        ' PASUL 4: Comprimăm muncitorii în interiorul departamentelor
        Return CompressWorkersLocally(designStructure)
    End Function

    ' Funcția care adună muncitorii la un loc (Skilled și Unskilled)
    Private Function CompressWorkersLocally(designStructure As Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))) As Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))

        For Each divKey In designStructure.Keys.ToList()
            For Each depKey In designStructure(divKey).Keys.ToList()

                Dim peopleList = designStructure(divKey)(depKey)
                Dim filteredList As New List(Of OrgChartNode)
                Dim foundGroups As New Dictionary(Of String, OrgChartNode)

                For Each node In peopleList
                    Dim cat = node.EmployeeData.HierarchyLevel

                    ' Grupăm dacă e Muncitor (Level 4) sau Necalificat (Level 5)
                    If cat = CInt(RoleCategory.Skilled_Level2) OrElse cat = CInt(RoleCategory.Unskilled) Then

                        Dim numeGrup = If(cat = CInt(RoleCategory.Unskilled), "UNSKILLED WORKERS", "SKILLED WORKERS")

                        If Not foundGroups.ContainsKey(numeGrup) Then
                            Dim groupNode As New OrgChartNode With {
                                .IsGroup = True,
                                .PeopleCount = 0,
                                .GroupTitle = numeGrup,
                                .EmployeeData = node.EmployeeData
                            }
                            foundGroups.Add(numeGrup, groupNode)
                            filteredList.Add(groupNode)
                        End If

                        foundGroups(numeGrup).PeopleCount += 1
                        foundGroups(numeGrup).HiddenMembers.Add(node.EmployeeData)
                    Else
                        ' Managerii și Inginerii rămân carduri individuale
                        filteredList.Add(node)
                    End If
                Next

                designStructure(divKey)(depKey) = filteredList
            Next
        Next

        Return designStructure
    End Function
End Class