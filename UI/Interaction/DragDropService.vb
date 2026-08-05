Imports System
Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading.Tasks
Imports System.Windows
Imports System.Windows.Controls

Public Class DragDropService

    Private ReadOnly _reassignEmployeeService As ReassignEmployeeService

    Public Sub New(reassignEmployeeService As ReassignEmployeeService)
        If reassignEmployeeService Is Nothing Then
            Throw New ArgumentNullException(NameOf(reassignEmployeeService))
        End If

        _reassignEmployeeService = reassignEmployeeService
    End Sub

    Public Async Function CompleteDropAsync(
        draggedCard As EmployeeCard,
        allCards As IEnumerable(Of EmployeeCard)
    ) As Task(Of EmployeeCard)

        If draggedCard Is Nothing OrElse
           draggedCard.NodeData Is Nothing OrElse
           draggedCard.NodeData.EmployeeData Is Nothing OrElse
           draggedCard.NodeData.IsGroup Then

            Return Nothing
        End If

        Dim targetCard As EmployeeCard =
            FindDropTarget(draggedCard, allCards)

        If targetCard Is Nothing Then
            ' Cardul a fost mutat doar pentru modificarea layoutului.
            Return Nothing
        End If

        Dim employeeId As Integer =
            draggedCard.NodeData.EmployeeData.EmployeeId

        Dim newManagerId As Integer =
            targetCard.NodeData.EmployeeData.EmployeeId

        Await _reassignEmployeeService.ReassignAsync(
            employeeId,
            newManagerId
        )

        Return targetCard
    End Function

    Private Function FindDropTarget(
        draggedCard As EmployeeCard,
        allCards As IEnumerable(Of EmployeeCard)
    ) As EmployeeCard

        If allCards Is Nothing Then
            Return Nothing
        End If

        Dim draggedBounds As Rect = GetCanvasBounds(draggedCard)

        If draggedBounds.IsEmpty Then
            Return Nothing
        End If

        ' Noul manager este cardul aflat sub centrul cardului mutat.
        Dim dropPoint As New Point(
            draggedBounds.Left + draggedBounds.Width / 2,
            draggedBounds.Top + draggedBounds.Height / 2
        )

        Return allCards.
            Where(
                Function(candidate)
                    Return IsValidTarget(
                        draggedCard,
                        candidate,
                        dropPoint
                    )
                End Function
            ).
            OrderBy(
                Function(candidate)
                    Return DistanceSquared(
                        dropPoint,
                        GetCardCenter(candidate)
                    )
                End Function
            ).
            FirstOrDefault()
    End Function

    Private Function IsValidTarget(
        draggedCard As EmployeeCard,
        candidate As EmployeeCard,
        dropPoint As Point
    ) As Boolean

        If candidate Is Nothing OrElse
           candidate Is draggedCard OrElse
           candidate.NodeData Is Nothing OrElse
           candidate.NodeData.EmployeeData Is Nothing OrElse
           candidate.NodeData.IsGroup OrElse
           Not candidate.IsVisible Then

            Return False
        End If

        Return GetCanvasBounds(candidate).Contains(dropPoint)
    End Function

    Private Function GetCanvasBounds(card As EmployeeCard) As Rect
        If card Is Nothing Then
            Return Rect.Empty
        End If

        Dim left As Double = Canvas.GetLeft(card)
        Dim top As Double = Canvas.GetTop(card)

        If Double.IsNaN(left) Then left = 0
        If Double.IsNaN(top) Then top = 0

        Dim cardWidth As Double = card.ActualWidth
        Dim cardHeight As Double = card.ActualHeight

        If cardWidth <= 0 Then
            cardWidth = card.RenderSize.Width
        End If

        If cardHeight <= 0 Then
            cardHeight = card.RenderSize.Height
        End If

        If cardWidth <= 0 OrElse cardHeight <= 0 Then
            Return Rect.Empty
        End If

        Return New Rect(left, top, cardWidth, cardHeight)
    End Function

    Private Function GetCardCenter(card As EmployeeCard) As Point
        Dim bounds As Rect = GetCanvasBounds(card)

        Return New Point(
            bounds.Left + bounds.Width / 2,
            bounds.Top + bounds.Height / 2
        )
    End Function

    Private Function DistanceSquared(
        firstPoint As Point,
        secondPoint As Point
    ) As Double

        Dim deltaX As Double = firstPoint.X - secondPoint.X
        Dim deltaY As Double = firstPoint.Y - secondPoint.Y

        Return deltaX * deltaX + deltaY * deltaY
    End Function

End Class