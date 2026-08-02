Imports System.Collections.Generic
Imports System.Linq
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Media
Imports System.Windows.Shapes

Public Class ConnectionManager

    Public Class Connection
        Public Parent As EmployeeCard
        Public Child As EmployeeCard
        Public LineObj As Polyline
    End Class

    Public Shared Sub ConnectLines(canvas As Canvas, cards As IEnumerable(Of EmployeeCard), activeConnections As List(Of Connection))
        For Each childCard In cards
            If childCard.NodeData Is Nothing OrElse childCard.NodeData.EmployeeData Is Nothing Then
                Continue For
            End If

            Dim managerId = childCard.NodeData.EmployeeData.ManagerId

            If managerId.HasValue AndAlso managerId.Value > 0 Then
                ' Căutăm cardul managerului
                Dim managerCard = cards.FirstOrDefault(Function(c) c.NodeData IsNot Nothing AndAlso Not c.NodeData.IsGroup AndAlso c.NodeData.EmployeeData IsNot Nothing AndAlso c.NodeData.EmployeeData.EmployeeId = managerId.Value)

                If managerCard IsNot Nothing Then
                    Dim legatura As New Polyline With {
                        .Stroke = New SolidColorBrush(Colors.Gray),
                        .StrokeThickness = 1.5,
                        .StrokeLineJoin = PenLineJoin.Round
                    }
                    Panel.SetZIndex(legatura, -2)
                    canvas.Children.Add(legatura)

                    activeConnections.Add(New Connection With {.Parent = managerCard, .Child = childCard, .LineObj = legatura})
                End If
            End If
        Next
        UpdateLines(activeConnections)
    End Sub

    Public Shared Sub UpdateLines(activeConnections As IEnumerable(Of Connection))
        If activeConnections Is Nothing Then Return

        For Each conn In activeConnections
            If conn.Parent Is Nothing OrElse conn.Child Is Nothing OrElse conn.LineObj Is Nothing Then Continue For

            Dim pX = Canvas.GetLeft(conn.Parent) + 110
            Dim pY = Canvas.GetTop(conn.Parent) + 65
            Dim cX = Canvas.GetLeft(conn.Child) + 110
            Dim cY = Canvas.GetTop(conn.Child)

            conn.LineObj.Points.Clear()
            Dim cotituraY = cY - 15

            conn.LineObj.Points.Add(New Point(pX, pY))
            conn.LineObj.Points.Add(New Point(pX, cotituraY))
            conn.LineObj.Points.Add(New Point(cX, cotituraY))
            conn.LineObj.Points.Add(New Point(cX, cY))
        Next
    End Sub

End Class
