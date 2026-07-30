Imports System.Windows

Module OrganigramGenerator

    ' Atributul <STAThread> este absolut obligatoriu pentru orice aplicație grafică (WPF/WinForms)
    <STAThread>
    Sub Main(args As String())
        ' Creăm motorul aplicației WPF
        Dim aplicatie As New Application()

        ' Pornim aplicația și deschidem planșa noastră interactivă
        aplicatie.Run(New MainWindow())
    End Sub

End Module