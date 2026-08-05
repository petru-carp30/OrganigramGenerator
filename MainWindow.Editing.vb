Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports OrganigramGenerator.ConnectionManager

Partial Public Class MainWindow
Private Sub OnCardSelected_Handler(sender As Object, e As Boolean)
    Dim card = TryCast(sender, EmployeeCard)
    If card Is Nothing Then Return

    Dim ctrlPressed = Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl)

    ' Dacă cardul e deja selectat într-o multi-selecție și NU se ține Ctrl,
    ' nu deselectăm restul — permitem drag-ul direct al grupului.
    If Not ctrlPressed AndAlso SelectedCards.Count > 1 AndAlso SelectedCards.Contains(card) Then
        Return
    End If

    _selectionManager.SelectCard(card, ctrlPressed)
End Sub

Private Sub OnCardMoved_Handler(sender As Object, e As Point)
    Dim card = TryCast(sender, EmployeeCard)
    If card Is Nothing Then Return

    Dim deltaX As Double = e.X
    Dim deltaY As Double = e.Y

    ' Determinăm lista de carduri care trebuie mutate
    Dim cardsToMove As New HashSet(Of EmployeeCard)

    If SelectedCards.Count > 1 AndAlso SelectedCards.Contains(card) Then
        ' CAZUL 1: Multi-selecție cu Ctrl+Click -> mutăm toate cardurile selectate
        For Each sc In SelectedCards
            cardsToMove.Add(sc)
        Next
    Else
        ' CAZUL 2: Un singur card -> mutăm cardul + toți subalternii recursiv
        cardsToMove.Add(card)
        CollectSubordinateCards(card, cardsToMove)
    End If

    ' Aplicăm delta pe toate cardurile adunate
    For Each c In cardsToMove
        Canvas.SetLeft(c, Canvas.GetLeft(c) + deltaX)
        Canvas.SetTop(c, Canvas.GetTop(c) + deltaY)
    Next

    UpdateLines()
End Sub

''' <summary>
''' Găsește recursiv toate cardurile subalterni (pe baza ManagerId) și le adaugă în set.
''' </summary>
Private Sub CollectSubordinateCards(parentCard As EmployeeCard, ByRef result As HashSet(Of EmployeeCard))
    If parentCard.NodeData Is Nothing OrElse parentCard.NodeData.EmployeeData Is Nothing Then Return
    Dim parentId = parentCard.NodeData.EmployeeData.EmployeeId

    For Each otherCard In ToateCardurile
        If result.Contains(otherCard) Then Continue For
        If otherCard.NodeData Is Nothing OrElse otherCard.NodeData.EmployeeData Is Nothing Then Continue For

        If otherCard.NodeData.EmployeeData.ManagerId.HasValue AndAlso
           otherCard.NodeData.EmployeeData.ManagerId.Value = parentId Then
            result.Add(otherCard)
            ' Recursiv: colectăm și subalternii subalternului
            CollectSubordinateCards(otherCard, result)
        End If
    Next
End Sub



Private Sub BtnEditMode_Click(sender As Object, e As RoutedEventArgs)
    IsEditMode = BtnEditMode.IsChecked.GetValueOrDefault()
    If IsEditMode Then
        BtnEditMode.Content = "✏️ Mod Editare: PORNIT"
        BtnEditMode.Background = New SolidColorBrush(Colors.Orange)
    Else
        BtnEditMode.Content = "🔒 Mod Editare: OPRIT"
        BtnEditMode.Background = New SolidColorBrush(Color.FromRgb(248, 113, 113))
    End If

    ' Actualizăm fiecare card existent
    For Each card In ToateCardurile
        card.IsEditMode = IsEditMode
    Next
End Sub

Private Sub ConnectLines(finalNodes As List(Of OrgChartNode))
    ConnectionManager.ConnectLines(OrgCanvas, ToateCardurile, activeConnections)
End Sub

Private Sub UpdateLines()
    ConnectionManager.UpdateLines(activeConnections)
End Sub

Private Sub AttachDragFinishedHandlers()
    For Each card As EmployeeCard In ToateCardurile
        RemoveHandler card.DragFinished, AddressOf OnCardDragFinished_Handler
        AddHandler card.DragFinished, AddressOf OnCardDragFinished_Handler
    Next
End Sub

Private Async Sub OnCardDragFinished_Handler(sender As Object, e As EventArgs)
    If Not IsEditMode Then
        Return
    End If

    Dim draggedCard As EmployeeCard = TryCast(sender, EmployeeCard)

    If draggedCard Is Nothing Then
        Return
    End If

    ' Multi-selecția modifică numai pozițiile vizuale.
    If SelectedCards.Count > 1 AndAlso SelectedCards.Contains(draggedCard) Then
        SnapDraggedCardsToGrid(draggedCard)
        Return
    End If

    If _dragDropService Is Nothing OrElse _employeeRepository Is Nothing Then
        SnapDraggedCardsToGrid(draggedCard)
        Return
    End If

    Try
        Dim employeeName As String = draggedCard.NodeData.EmployeeData.FullName
        Dim newManagerCard As EmployeeCard = Await _dragDropService.CompleteDropAsync(draggedCard, ToateCardurile)

        If newManagerCard Is Nothing Then
            ' Nu există reasignare, deci aliniem ramura la grid.
            SnapDraggedCardsToGrid(draggedCard)
            Return
        End If

        Dim managerName As String = newManagerCard.NodeData.EmployeeData.FullName
        Dim employees = Await _employeeRepository.GetEmployeesAsync()
        FlatEmployeesList = New List(Of Employee)(employees)

        RedrawChart(useSavedLayout:=False)
        MessageBox.Show($"{employeeName} a fost mutat sub {managerName}.", "Reasignare finalizată", MessageBoxButton.OK, MessageBoxImage.Information)
    Catch ex As Exception
        MessageBox.Show(ex.Message, "Mutare nepermisă", MessageBoxButton.OK, MessageBoxImage.Warning)
        RedrawChart()
    End Try
End Sub

Private Function SnapValueToGrid(value As Double) As Double
    Return Math.Round(value / LayoutSettings.SnapGridSize, MidpointRounding.AwayFromZero) * LayoutSettings.SnapGridSize
End Function

Private Sub SnapDraggedCardsToGrid(draggedCard As EmployeeCard)
    Dim cardsToSnap As New HashSet(Of EmployeeCard)()

    If SelectedCards.Count > 1 AndAlso SelectedCards.Contains(draggedCard) Then
        For Each selectedCard In SelectedCards
            cardsToSnap.Add(selectedCard)
        Next
    Else
        cardsToSnap.Add(draggedCard)
        CollectSubordinateCards(draggedCard, cardsToSnap)
    End If

    Dim currentX As Double = Canvas.GetLeft(draggedCard)
    Dim currentY As Double = Canvas.GetTop(draggedCard)

    If Double.IsNaN(currentX) Then currentX = 0
    If Double.IsNaN(currentY) Then currentY = 0

    Dim snappedX As Double = SnapValueToGrid(currentX)
    Dim snappedY As Double = SnapValueToGrid(currentY)
    Dim deltaX As Double = snappedX - currentX
    Dim deltaY As Double = snappedY - currentY

    For Each card In cardsToSnap
        Dim cardX As Double = Canvas.GetLeft(card)
        Dim cardY As Double = Canvas.GetTop(card)

        If Double.IsNaN(cardX) Then cardX = 0
        If Double.IsNaN(cardY) Then cardY = 0

        Canvas.SetLeft(card, cardX + deltaX)
        Canvas.SetTop(card, cardY + deltaY)
    Next

    UpdateLines()
End Sub
End Class
