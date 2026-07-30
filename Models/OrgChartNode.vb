' File: OrgChartNode.vb
Imports System.Collections.Generic

Public Class OrgChartNode
    ' The main person's data (or the template, if it's a group)
    Public Property EmployeeData As Employee

    ' The visible manager->subordinate list
    Public Property Subordinates As New List(Of OrgChartNode)

    ' Settings for worker groups
    Public Property IsGroup As Boolean = False
    Public Property PeopleCount As Integer = 1
    Public Property GroupTitle As String

    ' The "invisible" part - stores the actual people compressed under this node
    Public Property HiddenMembers As New List(Of Employee)
End Class