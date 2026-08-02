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

    Protected Overrides Sub OnMouseDown(e As MouseButtonEventArgs)
        MyBase.OnMouseDown(e)
        Dim canvasObj = TryCast(Me.Parent, Canvas)
        If canvasObj Is Nothing Then Return
        lastMousePos = e.GetPosition(canvasObj)
        isDragging = True
        CaptureMouse()
    End Sub


    Public Property IsEditMode As Boolean = False

    Private _isSelected As Boolean = False

    ' NOU: Variabilă care va ține minte culoarea bazei pentru acest card specific
    Private _culoareBaza As SolidColorBrush = New SolidColorBrush(Colors.Gray)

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

    Private isDragging As Boolean = False
    Private clickOffset As Point

    Public Sub New()
        InitializeComponent()
    End Sub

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
                Dim targetId = If(node.EmployeeData.PhotoId.HasValue, node.EmployeeData.PhotoId.Value, node.EmployeeData.EmployeeId)

                ' Căutăm un fișier care începe exact cu "ID_pic_" (ex: "3_pic_")
                Dim cautareFisier = Directory.GetFiles(picsFolder, $"{targetId}_pic_*.png")

                If cautareFisier.Length > 0 Then
                    Dim imagePath As String = cautareFisier(0)

                    Dim bitmap As New BitmapImage()
                    Using stream As New FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.Read)
                        bitmap.BeginInit()
                        bitmap.CacheOption = BitmapCacheOption.OnLoad
                        bitmap.StreamSource = stream
                        bitmap.EndInit()
                    End Using
                    bitmap.Freeze() ' Face imaginea sigură pentru a fi folosită pe mai multe thread-uri în WPF

                    ImgProfile.Source = bitmap
                Else
                    ImgProfile.Source = Nothing
                End If
            End If
        End If
    End Sub

    Protected Overrides Sub OnMouseLeftButtonDown(e As MouseButtonEventArgs)
        Dim isCtrlPressed As Boolean = Keyboard.IsKeyDown(Key.LeftCtrl) OrElse Keyboard.IsKeyDown(Key.RightCtrl)
        RaiseEvent CardSelected(Me, isCtrlPressed)

        ' Începem mutarea DOAR dacă Modul de Editare este pornit!
        If IsEditMode Then
            isDragging = True
            lastMousePos = e.GetPosition(TryCast(Me.Parent, Canvas))
            Me.CaptureMouse()
            Panel.SetZIndex(Me, 999)
            e.Handled = True
        End If
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If isDragging AndAlso IsEditMode Then
            Dim canvasObj = TryCast(Me.Parent, Canvas)
            If canvasObj Is Nothing Then Return

            Dim currentPos = e.GetPosition(canvasObj)
            Dim deltaX = currentPos.X - lastMousePos.X
            Dim deltaY = currentPos.Y - lastMousePos.Y
            lastMousePos = currentPos

            RaiseEvent CardMoved(Me, New Point(deltaX, deltaY))
        End If
    End Sub


    Protected Overrides Sub OnMouseLeftButtonUp(e As MouseButtonEventArgs)
        If isDragging Then
            isDragging = False
            Me.ReleaseMouseCapture()
            Panel.SetZIndex(Me, 1)

            ' Când eliberăm cardul, anunțăm MainWindow ca să verifice dacă l-am aruncat peste altcineva
            RaiseEvent CardMoved(Me, Nothing)
        End If
    End Sub

    Protected Overrides Sub OnMouseUp(e As MouseButtonEventArgs)
        MyBase.OnMouseUp(e)
        If isDragging Then
            isDragging = False
            ReleaseMouseCapture()
            RaiseEvent DragFinished(Me, EventArgs.Empty)
        End If
    End Sub

End Class