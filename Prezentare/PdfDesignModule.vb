' File: PdfDesignModule.vb
Imports System.Collections.Generic
Imports System.Linq
Imports System.Text
Imports System.Threading.Tasks
Imports PuppeteerSharp
Imports PuppeteerSharp.Media

Public Class PdfDesignModule

    ' 1. Generates the HTML structure with a compact grid layout (matching the Word reference)
    Public Function GenerateHtml(designStructure As Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))) As String
        Dim sb As New StringBuilder()

        ' --- CSS STYLES FOR A COMPACT, ORGANIZED LAYOUT ---
        sb.AppendLine("<!DOCTYPE html><html><head><meta charset='UTF-8'>")
        sb.AppendLine("<style>")
        sb.AppendLine("  @page { size: A3 landscape; margin: 10mm; background-color: #f4f6f8; }")
        sb.AppendLine("  body { font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; margin: 0; padding: 0; background-color: #f4f6f8; color: #333; }")
        sb.AppendLine("  .header-title { font-size: 20pt; font-weight: bold; margin-bottom: 20px; color: #1a1a1a; text-transform: uppercase; border-bottom: 2px solid #ccc; padding-bottom: 8px; text-align: center; }")

        ' Layout containers
        sb.AppendLine("  .main-container { width: 100%; text-align: center; }")

        ' Division Box - structured as a container block
        sb.AppendLine("  .division-box { border: 2px solid #512da8; background: #ffffff; margin: 0 auto 20px auto; padding: 15px; border-radius: 6px; display: inline-block; width: 98%; box-sizing: border-box; text-align: left; box-shadow: 0 2px 4px rgba(0,0,0,0.05); }")
        sb.AppendLine("  .division-title { background-color: #512da8; color: white; padding: 8px 12px; font-size: 11pt; font-weight: bold; text-transform: uppercase; margin-bottom: 15px; border-radius: 3px; text-align: center; }")

        ' Departments Grid System (Wraps nicely instead of one long horizontal line)
        sb.AppendLine("  .departments-grid { display: flex; flex-wrap: wrap; gap: 15px; justify-content: flex-start; align-items: flex-start; }")
        sb.AppendLine("  .department-col { background: #fafafa; border: 1px solid #e0e0e0; border-radius: 4px; padding: 8px; width: 220px; box-sizing: border-box; vertical-align: top; }")
        sb.AppendLine("  .department-title { background-color: #607d8b; color: white; padding: 5px; font-size: 8.5pt; font-weight: bold; text-align: center; margin-bottom: 10px; border-radius: 2px; text-transform: uppercase; }")

        ' Card Styles
        sb.AppendLine("  .card { border: 1px solid #cbd5e1; margin-bottom: 8px; width: 100%; display: table; background: #fff; border-radius: 3px; overflow: hidden; box-shadow: 1px 1px 3px rgba(0,0,0,0.05); }")
        sb.AppendLine("  .photo-area { display: table-cell; width: 40px; background: #e2e8f0; text-align: center; vertical-align: middle; font-size: 6.5pt; color: #475569; border-right: 1px solid #cbd5e1; font-weight: bold; }")
        sb.AppendLine("  .info-area { display: table-cell; padding: 5px 8px; font-size: 7.5pt; vertical-align: middle; text-align: left; }")
        sb.AppendLine("  .emp-name { font-weight: bold; font-size: 7.5pt; margin-bottom: 1px; color: #1e293b; }")
        sb.AppendLine("  .emp-role { font-size: 6pt; color: #64748b; line-height: 1.1; text-transform: uppercase; }")

        ' Group Card Styles (Dashed border for compressed groups)
        sb.AppendLine("  .card-group { border: 2px dashed #94a3b8; background-color: #f1f5f9; }")
        sb.AppendLine("  .group-icon { font-size: 13pt; background: #e2e8f0; }")

        ' Card Top Border Colors
        sb.AppendLine("  .color-red { border-top: 3px solid #e53935; }")
        sb.AppendLine("  .color-blue { border-top: 3px solid #1e88e5; }")
        sb.AppendLine("  .color-green { border-top: 3px solid #43a047; }")
        sb.AppendLine("  .color-yellow { border-top: 3px solid #fbc02d; }")
        sb.AppendLine("  .color-purple { border-top: 3px solid #8e24aa; }")

        sb.AppendLine("</style></head><body>")

        ' --- HTML BODY ---
        sb.AppendLine("<div class='header-title'>ORGANIGRAMA | AVAX SA GRECIA – SUCURSALA ROMANIA</div>")
        sb.AppendLine("<div class='main-container'>")

        ' Step 1: Draw Site Manager(s) at the top
        Dim siteManagers = ExtractSiteManagers(designStructure)
        If siteManagers.Count > 0 Then
            sb.AppendLine("<div style='margin: 0 auto 20px auto; width: 220px;'>")
            For Each sm In siteManagers
                sb.AppendLine(GenerateCardHtml(sm))
            Next
            sb.AppendLine("<div style='width: 2px; height: 20px; background: #7f8c8d; margin: 0 auto;'></div>")
            sb.AppendLine("</div>")
        End If

        ' Step 2: Draw Divisions as compact blocks
        For Each divKey In designStructure.Keys
            If designStructure(divKey).Values.All(Function(depList) depList.Count = 0) Then Continue For

            sb.AppendLine("<div class='division-box'>")
            sb.AppendLine($"<div class='division-title'>{divKey}</div>")
            sb.AppendLine("<div class='departments-grid'>")

            ' Step 3: Draw Departments inside the grid
            For Each depKey In designStructure(divKey).Keys
                Dim employeesInDep = designStructure(divKey)(depKey)
                If employeesInDep.Count = 0 Then Continue For

                sb.AppendLine("<div class='department-col'>")
                sb.AppendLine($"<div class='department-title'>{depKey}</div>")

                ' ORDONARE MAGICĂ:
                ' 1. DepartmentManager (Nivel 1)
                ' 2. Standalone (Contabili, Traducători etc. - Nivel 2)
                ' 3. Inginerii (Skilled_Level1 - Nivel 3)
                ' 4. Grupul Skilled (Nivel 4)
                ' 5. Grupul Unskilled (Nivel 5)
                Dim orderedEmployees = employeesInDep.OrderBy(Function(e) e.EmployeeData.HierarchyLevel).ToList()

                ' Step 4: Draw cards
                For Each node In orderedEmployees
                    ' Dacă este grup și dintr-un motiv anume nu are persoane (ex: 0), îl ignorăm
                    If node.IsGroup AndAlso node.PeopleCount = 0 Then Continue For

                    sb.AppendLine(GenerateCardHtml(node))
                Next

                sb.AppendLine("</div>") ' Close Department Col
            Next

            sb.AppendLine("</div>") ' Close Departments Grid
            sb.AppendLine("</div>") ' Close Division Box
        Next

        sb.AppendLine("</div>") ' Close Main Container
        sb.AppendLine("</body></html>")

        Return sb.ToString()
    End Function

    ' 2. Export to PDF via PuppeteerSharp
    Public Async Function ExportToPdfAsync(htmlContent As String, outputFilePath As String) As Task
        Await New BrowserFetcher().DownloadAsync()

        Using browser = Await Puppeteer.LaunchAsync(New LaunchOptions With {.Headless = True})
            Using page = Await browser.NewPageAsync()
                Await page.SetContentAsync(htmlContent)

                Dim pdfOptions As New PdfOptions() With {
                    .Format = PaperFormat.A3,
                    .Landscape = True,
                    .PrintBackground = True,
                    .MarginOptions = New PuppeteerSharp.Media.MarginOptions With {
                        .Top = "8mm", .Bottom = "8mm", .Left = "8mm", .Right = "8mm"
                    }
                }

                Await page.PdfAsync(outputFilePath, pdfOptions)
            End Using
        End Using
    End Function

    Private Function GenerateCardHtml(node As OrgChartNode) As String
        Dim sbCard As New StringBuilder()
        Dim colorClass = DetermineColorClass(node.EmployeeData.DivisionName, node.EmployeeData.DepartmentName)

        If node.IsGroup Then
            ' Group Card Design (Dashed border, showing total count like 30x Employees)
            sbCard.AppendLine($"<div class='card card-group {colorClass}'>")
            sbCard.AppendLine("  <div class='photo-area group-icon'>👥</div>")
            sbCard.AppendLine("  <div class='info-area'>")
            sbCard.AppendLine($"    <div class='emp-name'>{node.PeopleCount}x Employees</div>")
            sbCard.AppendLine($"    <div class='emp-role'>{node.GroupTitle}</div>")
            sbCard.AppendLine("  </div>")
            sbCard.AppendLine("</div>")
        Else
            ' Normal Employee Card Design
            sbCard.AppendLine($"<div class='card {colorClass}'>")
            Dim idAfisat = If(node.EmployeeData.PhotoId.HasValue, $"ID:{node.EmployeeData.PhotoId}", "ID")
            sbCard.AppendLine($"  <div class='photo-area'>{idAfisat}</div>")
            sbCard.AppendLine("  <div class='info-area'>")
            sbCard.AppendLine($"    <div class='emp-name'>{node.EmployeeData.FullName}</div>")
            sbCard.AppendLine($"    <div class='emp-role'>{node.EmployeeData.RoleNameEN}</div>")
            sbCard.AppendLine("  </div>")
            sbCard.AppendLine("</div>")
        End If

        Return sbCard.ToString()
    End Function

    Private Function ExtractSiteManagers(designStructure As Dictionary(Of String, Dictionary(Of String, List(Of OrgChartNode)))) As List(Of OrgChartNode)
        Dim siteManagers As New List(Of OrgChartNode)
        For Each divKey In designStructure.Keys.ToList()
            For Each depKey In designStructure(divKey).Keys.ToList()
                Dim managers = designStructure(divKey)(depKey).Where(Function(n) n.EmployeeData.HierarchyLevel = 0).ToList()
                siteManagers.AddRange(managers)
                designStructure(divKey)(depKey).RemoveAll(Function(n) n.EmployeeData.HierarchyLevel = 0)
            Next
        Next
        Return siteManagers
    End Function

    Private Function DetermineColorClass(division As String, department As String) As String
        Dim textToVerify = (division & " " & department).ToLower()
        If textToVerify.Contains("administrative") OrElse textToVerify.Contains("support") Then Return "color-blue"
        If textToVerify.Contains("logistics") OrElse textToVerify.Contains("maintenance") Then Return "color-green"
        If textToVerify.Contains("construction") Then Return "color-yellow"
        If textToVerify.Contains("commissioning") Then Return "color-purple"
        Return "color-red"
    End Function

End Class