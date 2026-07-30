Imports System.IO
Imports System.Collections.Generic

Public Class DebugVisualizer

    Public Shared Sub ExportTreeToText(flatList As List(Of Employee), outputPath As String)
        Dim dict As New Dictionary(Of Integer, OrgChartNode)
        Dim roots As New List(Of OrgChartNode)

        ' 1. Creăm nodurile
        For Each emp In flatList
            dict.Add(emp.EmployeeId, New OrgChartNode With {.EmployeeData = emp})
        Next

        ' 2. Le legăm STRICT pe baza ManagerId
        For Each node In dict.Values
            Dim mId = node.EmployeeData.ManagerId

            If mId.HasValue AndAlso dict.ContainsKey(mId.Value) Then
                dict(mId.Value).Subordinates.Add(node)
            Else
                ' Dacă nu are manager valid, e considerat rădăcină (Site Manager)
                roots.Add(node)
            End If
        Next

        ' 3. Scriem ierarhia în fișier text (cu spațieri pentru a vedea subordonarea)
        Using writer As New StreamWriter(outputPath)
            writer.WriteLine("=== STRUCTURA BRUTĂ (BAZATĂ STRICT PE MANAGER ID) ===")
            writer.WriteLine("Format: ■ [ID] NUME - FUNCȚIE (Divizie | Departament)")
            writer.WriteLine(New String("-"c, 50))
            writer.WriteLine()

            For Each root In roots
                WriteNodeRecursive(root, 0, writer)
            Next
        End Using
    End Sub

    Private Shared Sub WriteNodeRecursive(node As OrgChartNode, indentLevel As Integer, writer As StreamWriter)
        ' Generăm spațiile pentru a împinge subalternii la dreapta
        Dim indent As String = New String(" "c, indentLevel * 4)
        Dim emp = node.EmployeeData

        ' Semn vizual diferit pentru manageri vs angajați fără subalterni
        Dim icon As String = If(node.Subordinates.Count > 0, "▼", "├─")

        writer.WriteLine($"{indent}{icon} [{emp.EmployeeId}] {emp.FullName} - {emp.RoleNameEN} ({emp.DivisionName} | {emp.DepartmentName})")

        ' Apelăm recursiv pentru fiecare subaltern
        For Each child In node.Subordinates
            WriteNodeRecursive(child, indentLevel + 1, writer)
        Next
    End Sub

End Class