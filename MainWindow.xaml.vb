Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Shapes
Imports OrganigramGenerator.DivisionRenderer
Imports OrganigramGenerator.ConnectionManager

Public Class MainWindow
    Inherits Window

    ' --- STRUCTURI PENTRU NOUL SISTEM DE LAYOUT ---
    Private activeConnections As New List(Of Connection)
    Private ToateCardurile As New List(Of EmployeeCard)
    Private ReadOnly SelectedCards As New List(Of EmployeeCard)
    Private _selectionManager As CardSelectionManager
    Private DivisionContainers As New List(Of DivisionGroupContainer)
    Private _employeeRepository As IEmployeeRepository
    Private _dragDropService As DragDropService


    Private Property IsEditMode As Boolean = False
    Private FlatEmployeesList As New List(Of Employee) ' Memoria aplicației

    Private _renderer As DivisionRenderer
    Private ReadOnly _layoutEngine As New LayoutEngine() ' <<< adăugat

    ' Adaugă această linie în MainWindow.xaml.vb la nivelul clasei (lângă _layoutEngine)
    Private ReadOnly _dataOrgModule As New OrganizationChartService()

    Private ReadOnly configFilePath As String = IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "layout_config.txt")

    Public Sub New()
        InitializeComponent()
        _selectionManager = New CardSelectionManager(SelectedCards)
        ' Nu inițializăm renderer aici; îl creăm în Loaded când OrgCanvas este gata
    End Sub

    Private Sub MainWindow_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        ' Asigurăm colecțiile și canvas-ul sunt gata, apoi construim renderer-ul
        _renderer = New DivisionRenderer(
            OrgCanvas,
            ToateCardurile,
            DivisionContainers,
            AddressOf OnCardSelected_Handler,
            AddressOf OnCardMoved_Handler,
            AddressOf UpdateLines,
            Function() Me.IsEditMode
        )
        _selectionManager = New CardSelectionManager(SelectedCards)
    End Sub

    ' --- 1. ZOOM ---
    Private Sub MainScroll_PreviewMouseWheel(sender As Object, e As MouseWheelEventArgs)
        If Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl) Then
            e.Handled = True
            Dim zoomFactor As Double = 0.1
            If e.Delta > 0 Then
                CanvasScale.ScaleX += zoomFactor
                CanvasScale.ScaleY += zoomFactor
            Else
                If CanvasScale.ScaleX > 0.2 Then
                    CanvasScale.ScaleX -= zoomFactor
                    CanvasScale.ScaleY -= zoomFactor
                End If
            End If
        End If
    End Sub

    ' --- 2. ÎNCĂRCAREA ORGANIGRAMEI ---
    Private Async Sub BtnLoad_Click(sender As Object, e As RoutedEventArgs) Handles BtnLoad.Click
        Dim caleaCatreExcel As String = "C:\Users\carpp\Desktop\people1.xlsx"

        _employeeRepository = New ExcelEmployeeRepository(caleaCatreExcel)
        Dim validationService As New HierarchyValidationService()
        Dim reassignService As New ReassignEmployeeService(_employeeRepository, validationService)

        _dragDropService = New DragDropService(reassignService)

        Dim employees = Await _employeeRepository.GetEmployeesAsync()
        Dim hierarchyErrors As List(Of String) = Nothing
        Dim hierarchyIsValid As Boolean = validationService.ValidateHierarchy(employees, hierarchyErrors)

        If Not hierarchyIsValid Then
            MessageBox.Show(String.Join(Environment.NewLine, hierarchyErrors), "Ierarhie invalidă", MessageBoxButton.OK, MessageBoxImage.Warning)
            Return
        End If

        FlatEmployeesList = New List(Of Employee)(employees)

        RedrawChart()
    End Sub

    ' Actualizează metoda RedrawChart cu noul apel
    Private Sub RedrawChart(Optional useSavedLayout As Boolean = True)
        OrgCanvas.Children.Clear()
        activeConnections.Clear()
        ToateCardurile.Clear()
        SelectedCards.Clear()
        DivisionContainers.Clear()

        CanvasScale.ScaleX = 1.0
        CanvasScale.ScaleY = 1.0

        ' AICI S-A MODIFICAT APELUL: Apelăm clasa de organizare a datelor
        Dim roots = _dataOrgModule.ConstruiesteArboreNoduri(FlatEmployeesList)

        Dim finalNodes As New List(Of OrgChartNode)
        For Each r In roots
            CollectAllNodes(r, finalNodes)
        Next

        ' VERIFICĂM DACĂ EXISTĂ FIȘIERUL SALVAT
        If useSavedLayout AndAlso File.Exists(configFilePath) Then
            DeseneazaDinFisier(finalNodes)
        Else
            Dim layouts = _layoutEngine.GenerateDivisionLayouts(finalNodes)
            PackDivisionsAndDraw(layouts)
        End If

        ConnectLines(finalNodes)
        AttachDragFinishedHandlers()
    End Sub

    Private Sub DeseneazaDinFisier(finalNodes As List(Of OrgChartNode))
        ' 1. Citim coordonatele din fișierul text
        Dim coordonateSalvate As New Dictionary(Of String, Point)
        For Each linie In File.ReadAllLines(configFilePath)
            Dim parti = linie.Split(":"c)
            If parti.Length = 3 Then
                Dim id = parti(0)
                Dim x As Double
                Dim y As Double
                If Double.TryParse(parti(1), x) AndAlso Double.TryParse(parti(2), y) Then
                    coordonateSalvate(id) = New Point(x, y)
                End If
            End If
        Next

        Dim defaultNewX As Double = 100
        Dim defaultNewY As Double = 100

        ' 2. Grupăm oamenii pe divizii
        Dim groupedNodes = finalNodes.GroupBy(Function(n) If(n.EmployeeData IsNot Nothing AndAlso Not String.IsNullOrEmpty(n.EmployeeData.DivisionName), n.EmployeeData.DivisionName, "FĂRĂ DIVIZIE")).ToList()

        For Each grp In groupedNodes
            Dim areOameniNoi As Boolean = False
            Dim minX_Salvat As Double = Double.MaxValue
            Dim minY_Salvat As Double = Double.MaxValue

            For Each node In grp
                Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")

                If Not coordonateSalvate.ContainsKey(tempUniqueId) Then
                    areOameniNoi = True
                Else
                    Dim savedPos = coordonateSalvate(tempUniqueId)
                    If savedPos.X < minX_Salvat Then minX_Salvat = savedPos.X
                    If savedPos.Y < minY_Salvat Then minY_Salvat = savedPos.Y
                End If
            Next

            If areOameniNoi Then
                ' CAZUL 1: DIVIZIA ARE OAMENI NOI -> RECALCULARE MATEMATICĂ
                If minX_Salvat = Double.MaxValue Then
                    minX_Salvat = defaultNewX
                    minY_Salvat = defaultNewY
                    defaultNewY += 300
                End If

                Dim noduriDivizie = grp.ToList()
                Dim layoutGenerat = _layoutEngine.GenerateDivisionLayouts(noduriDivizie)(0)
                _renderer.DrawSingleDivisionBox(layoutGenerat, minX_Salvat - 30, minY_Salvat - 50)
            Else
                ' CAZUL 2: DIVIZIA ESTE INTACTĂ -> FOLOSIM POZIȚIILE SALVATE
                Dim minX As Double = Double.MaxValue
                Dim minY As Double = Double.MaxValue
                Dim maxX As Double = Double.MinValue
                Dim maxY As Double = Double.MinValue

                Dim savedPlacements As New List(Of LocalPosition)()

                For Each node In grp
                    Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                    Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")
                    Dim pozitie = coordonateSalvate(tempUniqueId)

                    If pozitie.X < minX Then minX = pozitie.X
                    If pozitie.Y < minY Then minY = pozitie.Y
                    If pozitie.X + 220 > maxX Then maxX = pozitie.X + 260
                    If pozitie.Y + 65 > maxY Then maxY = pozitie.Y + 100
                Next

                For Each node In grp
                    Dim idSef = If(node.EmployeeData IsNot Nothing AndAlso node.EmployeeData.ManagerId.HasValue, node.EmployeeData.ManagerId.Value, 0)
                    Dim tempUniqueId = If(node.IsGroup, $"G_{idSef}_{node.GroupTitle.Replace(" ", "")}", $"E_{node.EmployeeData.EmployeeId}")
                    Dim pozitie = coordonateSalvate(tempUniqueId)

                    savedPlacements.Add(New LocalPosition With {.Node = node, .X = pozitie.X - minX, .Y = pozitie.Y - minY})
                Next

                Dim padding As Double = 35
                Dim divLayout As New DivisionLayout With {
                    .DivisionName = grp.Key,
                    .Width = Math.Max(350, (maxX - minX) + padding * 2),
                    .Height = Math.Max(100, (maxY - minY) + padding * 2),
                    .Placements = savedPlacements
                }

                _renderer.DrawSingleDivisionBox(divLayout, minX, minY)
            End If
        Next
    End Sub

    Private Sub BtnSave_Click(sender As Object, e As RoutedEventArgs) Handles BtnSave.Click
        Dim liniiSalvate As New List(Of String)
        For Each card In ToateCardurile
            Dim x = Canvas.GetLeft(card)
            Dim y = Canvas.GetTop(card)
            liniiSalvate.Add($"{card.UniqueId}:{x}:{y}")
        Next
        File.WriteAllLines(configFilePath, liniiSalvate)
        MessageBox.Show("Layout-ul custom a fost salvat cu succes pe Desktop (layout_config.txt)!", "Succes")
    End Sub

    Private Sub BtnExportPdf_Click(sender As Object, e As RoutedEventArgs) Handles BtnExportPdf.Click
        Dim printDlg As New PrintDialog()
        If printDlg.ShowDialog() = True Then
            Try
                CanvasScale.ScaleX = 1.0
                CanvasScale.ScaleY = 1.0
                Dim bounds = VisualTreeHelper.GetDescendantBounds(OrgCanvas)

                If bounds.IsEmpty OrElse bounds.Width <= 0 Then Return

                Dim dpi As Double = 300.0
                Dim targetWidth As Integer = CInt(bounds.Width * (dpi / 96.0))
                Dim targetHeight As Integer = CInt(bounds.Height * (dpi / 96.0))

                Dim renderBitmap As New Media.Imaging.RenderTargetBitmap(targetWidth, targetHeight, dpi, dpi, PixelFormats.Pbgra32)

                OrgCanvas.Measure(New Size(bounds.Width, bounds.Height))
                OrgCanvas.Arrange(New Rect(New Point(0, 0), bounds.Size))
                Dim transformGhicita As New TranslateTransform(-bounds.X, -bounds.Y)
                OrgCanvas.LayoutTransform = transformGhicita

                renderBitmap.Render(OrgCanvas)
                OrgCanvas.LayoutTransform = Nothing

                Dim imageControl As New Image() With {
                    .Source = renderBitmap,
                    .Width = printDlg.PrintableAreaWidth,
                    .Stretch = Stretch.Uniform
                }

                imageControl.Measure(New Size(printDlg.PrintableAreaWidth, printDlg.PrintableAreaHeight))
                imageControl.Arrange(New Rect(0, 0, printDlg.PrintableAreaWidth, printDlg.PrintableAreaHeight))

                printDlg.PrintVisual(imageControl, "Organigrama_AVAX_HD")
                MessageBox.Show("PDF-ul a fost generat la calitate înaltă!", "Succes", MessageBoxButton.OK, MessageBoxImage.Information)
            Catch ex As Exception
                MessageBox.Show("Eroare la export: " & ex.Message, "Eroare", MessageBoxButton.OK, MessageBoxImage.Error)
            End Try
        End If
    End Sub

    Private Sub CollectAllNodes(node As OrgChartNode, ByRef list As List(Of OrgChartNode))
        list.Add(node)
        For Each child In node.Subordinates
            CollectAllNodes(child, list)
        Next
    End Sub

    Public Sub PackDivisionsAndDraw(layouts As List(Of DivisionLayout))
        If layouts Is Nothing OrElse layouts.Count = 0 Then Return

        ' 1. ETAJUL 1: Identificăm "SITE MANAGEMENT" (Vârful Piramidei)
        Dim siteLayout = layouts.FirstOrDefault(Function(l) l.DivisionName.ToUpper().Contains("SITE MANAGEMENT"))

        ' 2. Eliminăm Site Management din lista temporară pentru a le sorta pe restul
        Dim remainingLayouts = layouts.Where(Function(l) Not l.DivisionName.ToUpper().Contains("SITE MANAGEMENT")).ToList()

        ' 3. ETAJUL 3: Găsim divizia cea mai mare (Baza Piramidei).
        ' Folosim Height (înălțimea cutiei) ca să determinăm care are cei mai mulți oameni pe verticală
        Dim biggestLayout As DivisionLayout = Nothing
        If remainingLayouts.Count > 0 Then
            biggestLayout = remainingLayouts.OrderByDescending(Function(l) l.Height).First()
            remainingLayouts.Remove(biggestLayout) ' O scoatem și pe ea din listă
        End If

        ' 4. ETAJUL 2: Restul diviziilor formează rândul de mijloc
        Dim middleLayouts = remainingLayouts

        ' 5. MATEMATICA DE CENTRARE A PIRAMIDEI
        Dim SPATIU_X As Double = 80
        Dim SPATIU_Y As Double = 120

        ' Calculăm lățimea totală a rândului de mijloc ca să știm cât de lată e piramida la mijloc
        Dim totalMiddleWidth As Double = 0
        If middleLayouts.Count > 0 Then
            totalMiddleWidth = middleLayouts.Sum(Function(l) l.Width) + (middleLayouts.Count - 1) * SPATIU_X
        End If

        ' Aflăm care din cele 3 etaje este cel mai lat, pentru a stabili Centrul ecranului
        Dim w1 = If(siteLayout IsNot Nothing, siteLayout.Width, 0)
        Dim w2 = totalMiddleWidth
        Dim w3 = If(biggestLayout IsNot Nothing, biggestLayout.Width, 0)
        Dim maxRowWidth = Math.Max(w1, Math.Max(w2, w3))

        ' Axul central va fi la jumătatea celei mai late părți
        Dim CenterX As Double = (maxRowWidth / 2) + 100
        Dim currentY As Double = 50

        ' ========================================================
        ' DESENĂM ETAJUL 1: SITE MANAGEMENT (CENTRAT)
        ' ========================================================
        If siteLayout IsNot Nothing Then
            Dim startX = CenterX - (siteLayout.Width / 2)
            If startX < 50 Then startX = 50 ' Să nu iasă din ecran în stânga
            _renderer.DrawSingleDivisionBox(siteLayout, startX, currentY)
            currentY += siteLayout.Height + SPATIU_Y
        End If

        ' ========================================================
        ' DESENĂM ETAJUL 2: DIVIZIILE DE MIJLOC (CENTRATE CA GRUP)
        ' ========================================================
        If middleLayouts.Count > 0 Then
            Dim startX = CenterX - (totalMiddleWidth / 2)
            If startX < 50 Then startX = 50

            Dim maxMiddleHeight As Double = 0
            For Each div In middleLayouts
                _renderer.DrawSingleDivisionBox(div, startX, currentY)
                If div.Height > maxMiddleHeight Then maxMiddleHeight = div.Height

                startX += div.Width + SPATIU_X ' Avansăm spre dreapta pentru următoarea divizie
            Next
            currentY += maxMiddleHeight + SPATIU_Y
        End If

        ' ========================================================
        ' DESENĂM ETAJUL 3: BAZA (CEA MAI MARE DIVIZIE, CENTRATĂ)
        ' ========================================================
        If biggestLayout IsNot Nothing Then
            Dim startX = CenterX - (biggestLayout.Width / 2)
            If startX < 50 Then startX = 50

            _renderer.DrawSingleDivisionBox(biggestLayout, startX, currentY)
        End If
    End Sub

    ' --- 7. MUTAREA INDIVIDUALĂ A CARDURILOR ---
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
        If Not IsEditMode OrElse _dragDropService Is Nothing OrElse _employeeRepository Is Nothing Then
            Return
        End If

        Dim draggedCard As EmployeeCard = TryCast(sender, EmployeeCard)

        If draggedCard Is Nothing Then
            Return
        End If

        ' Multi-selecția modifică numai layoutul.
        ' Nu reasignăm accidental un singur angajat din selecție.
        If SelectedCards.Count > 1 AndAlso SelectedCards.Contains(draggedCard) Then
            Return
        End If

        Try
            Dim employeeName As String = draggedCard.NodeData.EmployeeData.FullName
            Dim newManagerCard As EmployeeCard = Await _dragDropService.CompleteDropAsync(draggedCard, ToateCardurile)

            If newManagerCard Is Nothing Then
                ' Nu a fost eliberat peste un card:
                ' păstrăm doar noua poziție vizuală.
                Return
            End If

            Dim managerName As String = newManagerCard.NodeData.EmployeeData.FullName

            ' Recitim Excelul după salvarea reasignării.
            Dim employees = Await _employeeRepository.GetEmployeesAsync()
            FlatEmployeesList = New List(Of Employee)(employees)

            ' Ierarhia s-a schimbat, deci nu folosim coordonatele vechi.
            RedrawChart(useSavedLayout:=False)

            MessageBox.Show($"{employeeName} a fost mutat sub {managerName}.", "Reasignare finalizată", MessageBoxButton.OK, MessageBoxImage.Information)
        Catch ex As Exception
            MessageBox.Show(ex.Message, "Mutare nepermisă", MessageBoxButton.OK, MessageBoxImage.Warning)

            ' Refacem organigrama pentru a anula vizual mutarea invalidă.
            RedrawChart()
        End Try
    End Sub


End Class
