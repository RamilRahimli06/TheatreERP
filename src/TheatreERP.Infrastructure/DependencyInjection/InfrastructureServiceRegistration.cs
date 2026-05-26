
// NOTE: AddPdfServices() is called from an extension method in
// PdfServiceRegistration.cs and should be chained in Program.cs:
//   builder.Services.AddInfrastructure(config)
//                   .AddPdfServices();
//
// It is kept separate so the QuestPDF licence bootstrap is isolated and
// clearly visible in the startup pipeline.
