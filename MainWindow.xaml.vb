Imports System.IO
Imports System.Windows
Imports OrganigramGenerator.ConnectionManager
Imports OrganigramGenerator.DivisionRenderer

Partial Public Class MainWindow
    Inherits Window

    Private activeConnections As New List(Of Connection)
    Private ToateCardurile As New List(Of EmployeeCard)
    Private ReadOnly SelectedCards As New List(Of EmployeeCard)
    Private DivisionContainers As New List(Of DivisionGroupContainer)

    Private _selectionManager As CardSelectionManager
    Private _employeeRepository As IEmployeeRepository
    Private _dragDropService As DragDropService
    Private _renderer As DivisionRenderer

    Private Property IsEditMode As Boolean = False
    Private FlatEmployeesList As New List(Of Employee)

    Private ReadOnly _layoutEngine As New LayoutEngine()
    Private ReadOnly _dataOrgModule As New OrganizationChartService()
    Private ReadOnly configFilePath As String = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "layout_config.txt")

    Public Sub New()
        InitializeComponent()
        _selectionManager = New CardSelectionManager(SelectedCards)
    End Sub

    Private Sub MainWindow_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        _renderer = New DivisionRenderer(
            OrgCanvas,
            ToateCardurile,
            DivisionContainers,
            AddressOf OnCardSelected_Handler,
            AddressOf OnCardMoved_Handler,
            AddressOf UpdateLines,
            Function() IsEditMode
        )

        _selectionManager = New CardSelectionManager(SelectedCards)
    End Sub
End Class
