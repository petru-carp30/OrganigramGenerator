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
    Public Event CardMoved As EventHandler(Of Point?)
    Public Event CardSelected As EventHandler(Of Boolean)

    Private _isSelected As Boolean = False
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
                    CardBorder.BorderBrush = New SolidColorBrush(Colors.SteelBlue)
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
            UniqueId = $"G_{parentId}_{node.GroupTitle.Replace(" ", "")}"
            NameText.Text = $"{node.PeopleCount}x Employees"
            RoleText.Text = node.GroupTitle
            DivText.Text = ""
            ImgProfile.DataContext = "👥"
            CardBorder.BorderBrush = New SolidColorBrush(Colors.Gray)
            CardBorder.BorderThickness = New Thickness(2)
        Else
            UniqueId = $"E_{node.EmployeeData.EmployeeId}"
            NameText.Text = node.EmployeeData.FullName
            RoleText.Text = node.EmployeeData.RoleNameEN

            Dim div = If(String.IsNullOrEmpty(node.EmployeeData.DivisionName), "-", node.EmployeeData.DivisionName)
            Dim dep = If(String.IsNullOrEmpty(node.EmployeeData.DepartmentName), "-", node.EmployeeData.DepartmentName)
            DivText.Text = $"{div} | {dep}"

            ' Căutăm folderul "pics" de pe Desktop
            Dim desktopPath As String = Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            Dim picsFolder As String = Path.Combine(desktopPath, "pics")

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

        isDragging = True
        clickOffset = e.GetPosition(Me)
        Me.CaptureMouse()
        Panel.SetZIndex(Me, 999)
        e.Handled = True
    End Sub

    Protected Overrides Sub OnMouseMove(e As MouseEventArgs)
        If isDragging Then
            Dim canvasObj As Canvas = TryCast(Me.Parent, Canvas)
            If canvasObj IsNot Nothing Then
                Dim mousePos = e.GetPosition(canvasObj)
                RaiseEvent CardMoved(Me, New Point(mousePos.X - clickOffset.X, mousePos.Y - clickOffset.Y))
            End If
        End If
    End Sub

    Protected Overrides Sub OnMouseLeftButtonUp(e As MouseButtonEventArgs)
        If isDragging Then
            isDragging = False
            Me.ReleaseMouseCapture()
            Panel.SetZIndex(Me, 1)

            Dim cX = Canvas.GetLeft(Me)
            Dim cY = Canvas.GetTop(Me)
            Canvas.SetLeft(Me, Math.Round(cX / 20) * 20)
            Canvas.SetTop(Me, Math.Round(cY / 20) * 20)

            RaiseEvent CardMoved(Me, Nothing)
        End If
    End Sub


End Class