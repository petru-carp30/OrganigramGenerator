Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media

Public Class DivisionRenderer

    Public NotInheritable Class LocalPosition
        Public Node As OrgChartNode
        Public X As Double
        Public Y As Double
    End Class

    Public NotInheritable Class DivisionLayout
        Public DivisionName As String
        Public Width As Double
        Public Height As Double
        Public Placements As New List(Of LocalPosition)
    End Class

    ' Injected dependencies
    Private ReadOnly _canvas As Canvas
    Private ReadOnly _allCards As IList(Of EmployeeCard)
    Private ReadOnly _divisionContainers As IList(Of DivisionGroupContainer)

    ' Handlers that match EmployeeCard events
    Private ReadOnly _cardSelectedHandler As EventHandler(Of Boolean)
    Private ReadOnly _cardMovedHandler As EventHandler(Of Point)

    Private ReadOnly _updateLines As Action
    Private ReadOnly _isEditMode As Func(Of Boolean)

    Public Sub New(canvas As Canvas,
                   allCards As IList(Of EmployeeCard),
                   divisionContainers As IList(Of DivisionGroupContainer),
                   cardSelectedHandler As EventHandler(Of Boolean),
                   cardMovedHandler As EventHandler(Of Point),
                   updateLines As Action,
                   isEditMode As Func(Of Boolean))

        _canvas = canvas
        _allCards = allCards
        _divisionContainers = divisionContainers
        _cardSelectedHandler = cardSelectedHandler
        _cardMovedHandler = cardMovedHandler
        _updateLines = updateLines
        _isEditMode = isEditMode
    End Sub

    Public Sub DrawSingleDivisionBox(div As DivisionLayout, boxX As Double, boxY As Double)
        Dim border As New Border With {
            .BorderBrush = New SolidColorBrush(Colors.SteelBlue),
            .BorderThickness = New Thickness(2),
            .Background = New SolidColorBrush(Color.FromArgb(20, 70, 130, 180)),
            .CornerRadius = New CornerRadius(8),
            .Cursor = Cursors.SizeAll,
            .Width = div.Width,
            .Height = div.Height
        }

        Dim titlu As New TextBlock With {
            .Text = $"📁 DIVIZIA: {div.DivisionName.ToUpper()}",
            .FontWeight = FontWeights.Bold,
            .FontSize = 13,
            .Foreground = New SolidColorBrush(Colors.DarkSlateBlue),
            .Margin = New Thickness(15, 10, 0, 0)
        }
        border.Child = titlu

        Canvas.SetLeft(border, boxX)
        Canvas.SetTop(border, boxY)
        Panel.SetZIndex(border, -5)
        _canvas.Children.Add(border)

        Dim divContainer As New DivisionGroupContainer With {
            .DivisionKey = div.DivisionName,
            .ContainerBorder = border
        }

        For Each pos In div.Placements
            Dim card As New EmployeeCard()
            card.IsEditMode = _isEditMode()
            Dim idSef = If(pos.Node.EmployeeData.ManagerId.HasValue, pos.Node.EmployeeData.ManagerId.Value, 0)
            card.IncarcaDate(pos.Node, idSef)

            Canvas.SetLeft(card, boxX + pos.X)
            Canvas.SetTop(card, boxY + pos.Y)

            _canvas.Children.Add(card)
            divContainer.IncludedCards.Add(card)
            _allCards.Add(card)

            ' Atașăm handler-ele primite prin constructor (semnături exacte)
            If _cardSelectedHandler IsNot Nothing Then
                AddHandler card.CardSelected, _cardSelectedHandler
            End If

            If _cardMovedHandler IsNot Nothing Then
                AddHandler card.CardMoved, _cardMovedHandler
            End If

        Next

        ' Logica de drag pentru cutia diviziei (Mod Editare)
        Dim isDraggingDiv As Boolean = False
        Dim lastMousePos As Point

        AddHandler border.MouseLeftButtonDown, Sub(sender As Object, e As MouseButtonEventArgs)
                                                   If _isEditMode IsNot Nothing AndAlso _isEditMode() Then
                                                       isDraggingDiv = True
                                                       lastMousePos = e.GetPosition(_canvas)
                                                       border.CaptureMouse()
                                                       e.Handled = True
                                                   End If
                                               End Sub

        AddHandler border.MouseMove, Sub(sender As Object, e As MouseEventArgs)
                                         If isDraggingDiv AndAlso _isEditMode IsNot Nothing AndAlso _isEditMode() Then
                                             Dim currentPos = e.GetPosition(_canvas)
                                             Dim deltaX = currentPos.X - lastMousePos.X
                                             Dim deltaY = currentPos.Y - lastMousePos.Y

                                             Canvas.SetLeft(border, Canvas.GetLeft(border) + deltaX)
                                             Canvas.SetTop(border, Canvas.GetTop(border) + deltaY)

                                             For Each card In divContainer.IncludedCards
                                                 Canvas.SetLeft(card, Canvas.GetLeft(card) + deltaX)
                                                 Canvas.SetTop(card, Canvas.GetTop(card) + deltaY)
                                             Next

                                             If _updateLines IsNot Nothing Then _updateLines()
                                             lastMousePos = currentPos
                                         End If
                                     End Sub

        AddHandler border.MouseLeftButtonUp, Sub(sender As Object, e As MouseButtonEventArgs)
                                                 If isDraggingDiv Then
                                                     isDraggingDiv = False
                                                     border.ReleaseMouseCapture()
                                                 End If
                                             End Sub

        _divisionContainers.Add(divContainer)
    End Sub

End Class
