<div align="center">

# OrganigramGenerator

**A Windows desktop application for generating, visualizing, editing, and exporting organizational charts.**

[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/UI-WPF-0C54C2)](https://learn.microsoft.com/dotnet/desktop/wpf/)
[![Visual Basic](https://img.shields.io/badge/Language-Visual%20Basic-512BD4)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Platform](https://img.shields.io/badge/Platform-Windows-0078D6?logo=windows)](https://www.microsoft.com/windows)

</div>

## Overview

OrganigramGenerator is a WPF application written in Visual Basic .NET that builds an interactive organizational chart from employee data.

The application reads employee information from an Excel file, validates the reporting hierarchy, automatically groups employees by division, calculates the chart layout, and renders manager–subordinate relationships on an interactive canvas.

It also provides an editing mode for reorganizing the hierarchy through drag and drop, saving custom card positions, zooming and navigating large charts, and printing the complete chart to PDF through the Windows print dialog.

## Features

* Generate an organizational chart from an Excel workbook.
* Automatically build manager–subordinate relationships.
* Group employees and departments by division.
* Display individual employees or aggregated worker groups.
* Validate the hierarchy before rendering it.
* Detect duplicate employee IDs, missing managers, invalid roots, and hierarchy cycles.
* Move an employee and their complete subordinate branch.
* Reassign employees to a new manager using drag and drop.
* Prevent invalid reassignments that would create circular reporting relationships.
* Select and move multiple employee cards using `Ctrl + Click`.
* Snap moved cards to a layout grid.
* Save custom card positions to a local configuration file.
* Restore saved positions when the chart is loaded again.
* Zoom using `Ctrl + Mouse Wheel`.
* Navigate vertically using the mouse wheel.
* Automatically fit the complete chart inside the application window.
* Print the complete organizational chart on a single page.
* Export to PDF by selecting **Microsoft Print to PDF** in the Windows print dialog.
* Experimental repository implementations for Excel, SQL Server, and API data sources.

## Technology Stack

| Technology            | Purpose                                                         |
| --------------------- | --------------------------------------------------------------- |
| Visual Basic .NET     | Main programming language                                       |
| .NET 10               | Application runtime and framework                               |
| WPF                   | Desktop user interface and chart rendering                      |
| ClosedXML             | Updating employee assignments in Excel files                    |
| ExcelDataReader       | Reading employee data from Excel files                          |
| PDFsharp              | PDF-related functionality and future export support             |
| PuppeteerSharp        | Available for alternative document and PDF rendering approaches |
| System.Data.SqlClient | SQL Server connectivity                                         |

## Project Structure

```text
OrganigramGenerator/
├── Application/
│   ├── OrganizationChartService.vb
│   └── ReassignEmployeeService.vb
├── Data/
│   ├── Api/
│   │   └── ApiEmployeeRepository.vb
│   ├── Excel/
│   │   └── ExcelEmployeeRepository.vb
│   ├── Sql/
│   │   └── SqlEmployeeRepository.vb
│   └── IEmployeeRepository.vb
├── Domain/
│   ├── Models/
│   │   ├── Employee.vb
│   │   └── OrgChartNode.vb
│   └── Services/
│       └── HierarchyValidationService.vb
├── HierarchyLogic/
│   └── ConfigurationEngine.vb
├── Prezentare/
│   ├── DebugVisualizer.vb
│   └── PdfDesignModule.vb
├── UI/
│   ├── Controls/
│   │   ├── EmployeeCard.xaml
│   │   └── EmployeeCard.xaml.vb
│   ├── Interaction/
│   └── Rendering/
│       ├── ConnectionManager.vb
│       ├── DivisionGroupContainer.vb
│       ├── LayoutEngine.vb
│       └── LayoutSettings.vb
├── MainWindow.xaml
├── MainWindow.xaml.vb
├── MainWindow.DataLayout.vb
├── MainWindow.Editing.vb
├── MainWindow.Pdf.vb
├── MainWindow.View.vb
└── OrganigramGenerator.vbproj
```

## Architecture

The project separates responsibilities into several layers:

* **Domain** contains the employee and organizational-chart models, together with hierarchy validation rules.
* **Data** defines the employee repository contract and implementations for Excel, SQL Server, and API-based data sources.
* **Application** builds the organizational tree and coordinates employee reassignment.
* **HierarchyLogic** contains configuration rules used when processing employee records.
* **UI** contains employee cards, interaction services, layout calculation, division rendering, and connection-line management.
* **MainWindow partial classes** separate loading, layout, editing, navigation, and printing logic.

## Requirements

* Windows 10 or Windows 11
* .NET 10 SDK
* An IDE with support for Visual Basic, WPF, and .NET 10
* An Excel workbook containing the required employee columns

## Installation

Clone the repository:

```bash
git clone https://github.com/petru-carp30/OrganigramGenerator.git
cd OrganigramGenerator
```

Restore the NuGet packages:

```bash
dotnet restore
```

Build the project:

```bash
dotnet build OrganigramGenerator.vbproj
```

Run the application:

```bash
dotnet run --project OrganigramGenerator.vbproj
```

The project can also be opened through `OrganigramGenerator.slnx` in a compatible IDE.

## Excel Data Format

The current Excel repository reads data from the first worksheet. The columns must appear in the following order:

| Column | Field            | Required | Description                                                  |
| ------ | ---------------- | -------: | ------------------------------------------------------------ |
| A      | `EmployeeId`     |      Yes | Unique numeric employee identifier                           |
| B      | `FullName`       |      Yes | Employee name                                                |
| C      | `DivisionId`     |       No | Numeric division identifier                                  |
| D      | `DivisionName`   |       No | Division name                                                |
| E      | `DepartmentId`   |      Yes | Numeric department identifier                                |
| F      | `DepartmentName` |       No | Department name                                              |
| G      | `PhotoId`        |       No | Optional photo identifier                                    |
| H      | `ManagerId`      |       No | Direct manager ID; use `-1` or an empty value for no manager |
| I      | `RoleId`         |       No | Numeric role identifier                                      |
| J      | `RoleNameEN`     |       No | Employee role in English                                     |
| K      | `OrgChartMode`   |       No | Controls how the employee is displayed                       |
| L      | `CardColorHex`   |       No | Custom employee-card color, such as `#3B82F6`                |

### OrgChartMode values

| Value | Behaviour                                            |
| ----: | ---------------------------------------------------- |
|  `-1` | Ignore the employee and do not add them to the chart |
|   `0` | Include the employee in an aggregated worker group   |
|   `1` | Display the employee as an individual card           |

When `OrgChartMode` is empty or invalid, the application uses `1` by default.

## Configure the Excel File

The Excel path is currently configured directly in `MainWindow.DataLayout.vb`:

```vb
Dim caleaCatreExcel As String = "C:\Users\carpp\Desktop\people1.xlsx"
```

Replace it with the path to your own workbook:

```vb
Dim caleaCatreExcel As String = "C:\Path\To\Your\employees.xlsx"
```

A future improvement should replace this hardcoded path with an `OpenFileDialog` or an application configuration setting.

## Usage

### 1. Load the chart

Start the application and press **Încarcă Organigrama**.

Before drawing the chart, the application validates the employee hierarchy. The chart is not rendered when critical problems are detected.

### 2. Navigate the chart

* Hold `Ctrl` and use the mouse wheel to zoom in or out.
* Use the mouse wheel without `Ctrl` to scroll vertically.
* Press **Încadrează tot** to fit the complete chart inside the visible window.

### 3. Enable editing

Press **Mod Editare** to enable card movement and employee reassignment.

* Drag one employee card to move the employee together with all subordinate cards.
* Drop an employee over another employee card to assign the target employee as the new manager.
* Hold `Ctrl` and click multiple cards to move them as a visual group.
* Multi-card movement changes only visual positions and does not modify reporting relationships.

When an employee is reassigned, the employee also receives the new manager's division and department assignment in the Excel file.

### 4. Save the layout

Press **Salvează Configurația** to store the current card coordinates.

The application creates:

```text
Desktop/layout_config.txt
```

When the chart is loaded again, saved positions are reused for unchanged divisions. Divisions containing new employees are recalculated automatically.

### 5. Export to PDF

Press **Exportă PDF**, then select **Microsoft Print to PDF** from the Windows print dialog.

The application calculates the visible chart bounds, scales the complete chart to the selected printable page, centers it, and temporarily disables visual effects to improve print clarity.

For the best result, select a landscape paper format such as A3 when the organizational chart is wide.

## Hierarchy Validation

The application checks the following conditions before rendering or modifying the chart:

* Employee IDs must be unique.
* A manager ID must reference an existing employee.
* An employee cannot be their own manager.
* Negative manager IDs are invalid, except `-1`, which represents no direct manager.
* The hierarchy must not contain circular manager relationships.
* A reassignment cannot place an employee below one of their own subordinates.
* Employees cannot be assigned below generated group cards.
* The hierarchy cannot contain multiple real root managers.

## Data Sources

### Excel

The Excel repository is the active data source used by the current main window. It supports both reading employee records and updating manager, division, and department assignments.

### SQL Server

A SQL Server repository prototype is included in `Data/Sql/SqlEmployeeRepository.vb`.

Before using it:

1. Move the connection string into a secure configuration source.
2. Add valid credentials through environment variables or a secret manager.
3. Ensure the SQL query returns all fields expected by the `Employee` model.
4. Implement the `IEmployeeRepository` interface if the SQL source should support drag-and-drop updates.
5. Replace the Excel repository initialization in `MainWindow.DataLayout.vb`.

Never commit database passwords or production credentials to the repository.

### API

`ApiEmployeeRepository.vb` is currently a placeholder for a future API integration.

## Current Limitations

* The Excel file path is hardcoded.
* The application uses the first Excel worksheet only.
* The PDF button currently uses the Windows print system rather than saving directly with a dedicated PDF renderer.
* SQL Server integration is incomplete and is not the active repository.
* API integration has not yet been implemented.
* Automated tests are not currently included.
* The saved layout file is stored on the current user's Desktop.
* The repository does not currently contain screenshots, packaged releases, or an installer.

## Suggested Improvements

* Add an Excel file picker.
* Store the selected data-source path in application settings.
* Add direct vector PDF export.
* Add import validation with row and column error reporting.
* Add undo and redo support for visual changes and hierarchy reassignments.
* Add search and filtering by employee, department, and division.
* Add configurable page sizes and PDF orientation.
* Add unit tests for hierarchy validation and tree generation.
* Add integration tests for Excel updates.
* Complete the SQL Server and API repositories.
* Add an installer and GitHub release workflow.
* Add application screenshots or an animated demonstration.

## Contributing

Contributions are welcome.

1. Fork the repository.

2. Create a feature branch:

   ```bash
   git checkout -b feature/your-feature-name
   ```

3. Commit your changes:

   ```bash
   git commit -m "Add your feature"
   ```

4. Push the branch:

   ```bash
   git push origin feature/your-feature-name
   ```

5. Open a pull request.

## License

No license file is currently included in this repository. Until a license is added, the source code remains under the default copyright protections of its author.

## Author

Developed by [Petru Carp](https://github.com/petru-carp30).
