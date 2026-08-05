Imports System.IO
Imports System.Windows
Imports System.Windows.Controls
Imports System.Windows.Input
Imports System.Windows.Media
Imports System.Windows.Media.Imaging

Public Class EmployeeCard
    Inherits UserControl

    Public Property NodeData As OrgChartNode
    Public Property UniqueId As String

    ' Definirea corectă a delegatului pentru evenimente
    Public Event CardSelected As EventHandler(Of Boolean)
    Public Event CardMoved As EventHandler(Of Point)    ' trimite delta: (deltaX, deltaY)
    Public Event DragFinished As EventHandler          ' semnalează sfârșitul drag

    Private lastMousePos As Point

    Public Property IsEditMode As Boolean = False

    Private _isSelected As Boolean = False
    Private isDragging As Boolean = False

    ' NOU: Variabilă care va ține minte culoarea bazei pentru acest card specific
    Private _culoareBaza As SolidColorBrush = New SolidColorBrush(Colors.Gray)

    Public Sub New()
        InitializeComponent()
    End Sub

    Public Property IsSelected As Boolean
        Get
            Return _isSelected
        End Get
        Set(value As Boolean)
            _isSelected = value
            If _isSelected Then
                CardBorder.BorderBrush = New SolidColorBrush(Colors.ForestGreen)
                CardBorder.BorderThickness = New Thickness(3)
            Else
                If NodeData.IsGroup Then
                    CardBorder.BorderBrush = New SolidColorBrush(Colors.Gray)
                    CardBorder.BorderThickness = New Thickness(2)
                Else
                    ' NOU: Aici nu îl mai facem albastru forțat, ci îi dăm înapoi culoarea lui!
                    CardBorder.BorderBrush = _culoareBaza
                    CardBorder.BorderThickness = New Thickness(1, 4, 1, 1)
                End If
            End If
        End Set
    End Property

    Public Sub IncarcaDate(node As OrgChartNode, parentId As Integer)
        NodeData = node

        If node.IsGroup Then
            ' --- ESTE GRUP ---
            UniqueId = $"G_{parentId}_{node.GroupTitle.Replace(" ", "")}"
            NameText.Text = $"{node.PeopleCount}x Employees"
            RoleText.Text = node.GroupTitle
            DivText.Text = ""

            ' AICI ESTE MAGIA: Ascundem controlul de imagine și arătăm vectorul!
            ImgProfile.Visibility = Visibility.Collapsed
            IconGroup.Visibility = Visibility.Visible

            CardBorder.BorderBrush = New SolidColorBrush(Colors.Gray)
            CardBorder.BorderThickness = New Thickness(2)
        Else
            ' --- ESTE ANGAJAT INDIVIDUAL ---
            ' Aici facem invers: Ne asigurăm că poza e vizibilă și vectorul este ascuns!
            ImgProfile.Visibility = Visibility.Visible
            IconGroup.Visibility = Visibility.Collapsed

            UniqueId = $"E_{node.EmployeeData.EmployeeId}"
            NameText.Text = node.EmployeeData.FullName
            RoleText.Text = node.EmployeeData.RoleNameEN
            If String.IsNullOrWhiteSpace(node.EmployeeData.DepartmentName) Then
                DivText.Text = ""
                DivText.Visibility = Visibility.Collapsed
            Else
                DivText.Text = node.EmployeeData.DepartmentName
                DivText.Visibility = Visibility.Visible
            End If

            ' Căutăm folderul "pics" de pe Desktop
            Dim desktopPath As String = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            Dim picsFolder As String = Path.Combine(desktopPath, "pics")

            ' --- APLICAREA CULORII HEX (Și salvarea ei în memorie) ---
            ' Setăm gri-ul ca default din start
            _culoareBaza = New SolidColorBrush(Colors.Gray)

            If Not String.IsNullOrEmpty(node.EmployeeData.CardColorHex) Then
                Try
                    ' Convertim string-ul de tip #HEX într-un SolidColorBrush
                    Dim brushConv As New BrushConverter()
                    _culoareBaza = DirectCast(brushConv.ConvertFromString(node.EmployeeData.CardColorHex), SolidColorBrush)
                Catch ex As Exception
                    ' Dacă e eroare (ex: a scris cineva un cuvânt invalid în loc de cod HEX), rămâne gri
                    _culoareBaza = New SolidColorBrush(Colors.Gray)
                End Try
            End If

            ' Aplicăm culoarea pe marginea cardului
            CardBorder.BorderBrush = _culoareBaza
            CardBorder.BorderThickness = New Thickness(1, 4, 1, 1)

            If Directory.Exists(picsFolder) AndAlso node.EmployeeData IsNot Nothing Then
                ' Luăm ID-ul angajatului (sau PhotoId, poți folosi EmployeeId dacă PhotoId e gol)
                Dim targetId As Integer? = Nothing

                If node.EmployeeData.PhotoId.HasValue Then
                    If node.EmployeeData.PhotoId.Value > 0 Then
                        targetId = node.EmployeeData.PhotoId.Value
                    End If
                Else
                    targetId = node.EmployeeData.EmployeeId
                End If

                ImgProfile.Source = Nothing

                If Directory.Exists(picsFolder) AndAlso targetId.HasValue Then
                    Dim cautareFisier =
                    Directory.GetFiles(
                        picsFolder,
                        $"{targetId.Value}_pic_*.png"
                    )

                    If cautareFisier.Length > 0 Then
                        Dim bitmap As New BitmapImage()

                        Using stream As New FileStream(
                        cautareFisier(0),
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.Read
                    )
                            bitmap.BeginInit()
                            bitmap.CacheOption = BitmapCacheOption.OnLoad
                            bitmap.StreamSource = stream
                            bitmap.EndInit()
                        End Using

                        bitmap.Freeze()
                        ImgProfile.Source = bitmap
                    End If
                End If
            End If
        End If
    End Sub

    Protected Overrides Sub OnMouseLeftButtonDown(e As MouseButtonEventArgs)
        MyBase.OnMouseLeftButtonDown(e)

        Dim isCtrlPressed As Boolean = Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl)

        RaiseEvent CardSelected(Me, isCtrlPressed)

        If Not IsEditMode Then
            Return
        End If

        Dim canvasObj As Canvas = TryCast(Me.Parent, Canvas)

        If canvasObj Is Nothing Then
            Return
        End If

        isDragging = True
        lastMousePos = e.GetPosition(canvasObj)

        CaptureMouse()
        Panel.SetZIndex(Me, 999)

        e.Handled = True
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        MyBase.OnMouseMove(e)

        If Not isDragging OrElse Not IsEditMode Then
            Return
        End If

        Dim canvasObj As Canvas = TryCast(Me.Parent, Canvas)

        If canvasObj Is Nothing Then
            Return
        End If

        Dim currentPosition As Point = e.GetPosition(canvasObj)

        Dim movementDelta As New Point(currentPosition.X - lastMousePos.X, currentPosition.Y - lastMousePos.Y)

        lastMousePos = currentPosition

        RaiseEvent CardMoved(Me, movementDelta)
    End Sub

    Protected Overrides Sub OnMouseLeftButtonUp(e As MouseButtonEventArgs)
        MyBase.OnMouseLeftButtonUp(e)

        If Not isDragging Then
            Return
        End If

        isDragging = False

        ReleaseMouseCapture()
        Panel.SetZIndex(Me, 1)

        RaiseEvent DragFinished(Me, EventArgs.Empty)

        e.Handled = True
    End Sub

End Class