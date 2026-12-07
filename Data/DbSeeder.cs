using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using LMS.Models.Entities;

namespace LMS.Data
{
    public static class DbSeeder
    {
        public static async Task SeedData(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
            var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = serviceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var logger = serviceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

            if (!await roleManager.RoleExistsAsync("Admin"))
                await roleManager.CreateAsync(new ApplicationRole { Name = "Admin", Description = "System Administrator", IsSystemRole = true, NormalizedName = "ADMIN" });

            if (!await roleManager.RoleExistsAsync("Instructor"))
                await roleManager.CreateAsync(new ApplicationRole { Name = "Instructor", Description = "Course Instructor", IsSystemRole = true, NormalizedName = "INSTRUCTOR" });

            if (!await roleManager.RoleExistsAsync("Student"))
                await roleManager.CreateAsync(new ApplicationRole { Name = "Student", Description = "Student", IsSystemRole = true, NormalizedName = "STUDENT" });

            if (!await roleManager.RoleExistsAsync("CourseSupervisor"))
                await roleManager.CreateAsync(new ApplicationRole { Name = "CourseSupervisor", Description = "Course Supervisor", IsSystemRole = true, NormalizedName = "COURSESUPERVISOR" });

            var configuredEmail = configuration["Seed:AdminEmail"];
            var configuredPassword = configuration["Seed:AdminPassword"];
            var hasConfiguredAdmin = !string.IsNullOrWhiteSpace(configuredEmail) && !string.IsNullOrWhiteSpace(configuredPassword);

            // Admin credentials always come from configuration (appsettings.Development.json
            // in development, environment variables in deployed environments). The password
            // is never hardcoded in source.
            if (!hasConfiguredAdmin)
            {
                logger.LogWarning("No Seed:AdminEmail/Seed:AdminPassword configured. Skipping admin account creation. Set these via environment variables (Seed__AdminEmail / Seed__AdminPassword).");
            }
            else
            {
                var adminEmail = configuredEmail!;
                var adminPassword = configuredPassword!;
                var admin = await userManager.FindByEmailAsync(adminEmail);
                if (admin == null)
                {
                    admin = new ApplicationUser
                    {
                        UserName = adminEmail,
                        Email = adminEmail,
                        FirstName = "Admin",
                        LastName = "System",
                        EmailConfirmed = true,
                        IsActive = true,
                        PhoneNumber = "01000000000"
                    };
                    var result = await userManager.CreateAsync(admin, adminPassword);
                    if (result.Succeeded)
                    {
                        await userManager.AddToRoleAsync(admin, "Admin");
                        logger.LogInformation("Seeded admin account {Email} from configuration", adminEmail);
                    }
                    else
                    {
                        logger.LogError("Failed to seed admin account: {Errors}", string.Join(" | ", result.Errors.Select(e => e.Description)));
                    }
                }
                else
                {
                    var currentRoles = await userManager.GetRolesAsync(admin);
                    if (!currentRoles.Contains("Admin"))
                        await userManager.AddToRoleAsync(admin, "Admin");

                    var unwantedRoles = currentRoles.Where(r => r != "Admin").ToList();
                    if (unwantedRoles.Any())
                        await userManager.RemoveFromRolesAsync(admin, unwantedRoles);
                }
            }

            if (!await context.Categories.AnyAsync())
            {
                var categories = new List<Category>
                {
                    new Category { Name = "تطوير الويب", NameEn = "Web Development", Icon = "bi-code-slash", DisplayOrder = 1, IsActive = true, Description = "دورات تطوير مواقع الويب" },
                    new Category { Name = "تطوير التطبيقات", NameEn = "App Development", Icon = "bi-phone", DisplayOrder = 2, IsActive = true, Description = "دورات تطوير تطبيقات الموبايل" },
                    new Category { Name = "علوم البيانات", NameEn = "Data Science", Icon = "bi-bar-chart", DisplayOrder = 3, IsActive = true, Description = "دورات علوم البيانات والذكاء الاصطناعي" },
                    new Category { Name = "التصميم", NameEn = "Design", Icon = "bi-palette", DisplayOrder = 4, IsActive = true, Description = "دورات التصميم الجرافيكي" },
                    new Category { Name = "الشبكات والأمن", NameEn = "Networking & Security", Icon = "bi-shield", DisplayOrder = 5, IsActive = true, Description = "دورات الشبكات وأمن المعلومات" },
                    new Category { Name = "المهارات الشخصية", NameEn = "Soft Skills", Icon = "bi-people", DisplayOrder = 6, IsActive = true, Description = "دورات تطوير الذات والمهارات الشخصية" }
                };
                await context.Categories.AddRangeAsync(categories);
                await context.SaveChangesAsync();

                var subCategories = new List<Category>
                {
                    new Category { Name = "PHP & Laravel", ParentCategoryId = categories[0].Id, DisplayOrder = 1, IsActive = true },
                    new Category { Name = "C# & .NET", ParentCategoryId = categories[0].Id, DisplayOrder = 2, IsActive = true },
                    new Category { Name = "Python & Django", ParentCategoryId = categories[0].Id, DisplayOrder = 3, IsActive = true },
                    new Category { Name = "Flutter", ParentCategoryId = categories[1].Id, DisplayOrder = 1, IsActive = true },
                    new Category { Name = "React Native", ParentCategoryId = categories[1].Id, DisplayOrder = 2, IsActive = true }
                };
                await context.Categories.AddRangeAsync(subCategories);
                await context.SaveChangesAsync();
            }

            if (!await context.Subscriptions.AnyAsync())
            {
                var subscriptions = new List<Subscription>
                {
                    new Subscription { Name = "Basic", NameEn = "Basic", MonthlyPrice = 200, YearlyPrice = 2000, DurationDays = 30, Type = SubscriptionType.Monthly, MaxCourses = 5, IncludesLiveSessions = false, IncludesCertificates = true, IncludesDownloads = false, IsActive = true, DisplayOrder = 1 },
                    new Subscription { Name = "Premium", NameEn = "Premium", MonthlyPrice = 500, YearlyPrice = 5000, DurationDays = 30, Type = SubscriptionType.Monthly, MaxCourses = 15, IncludesLiveSessions = true, IncludesCertificates = true, IncludesDownloads = true, PrioritySupport = 1, IsActive = true, DisplayOrder = 2 },
                    new Subscription { Name = "Unlimited", NameEn = "Unlimited", MonthlyPrice = 1000, YearlyPrice = 10000, DurationDays = 30, Type = SubscriptionType.Monthly, MaxCourses = 999, IncludesLiveSessions = true, IncludesCertificates = true, IncludesDownloads = true, PrioritySupport = 2, IsActive = true, DisplayOrder = 3 }
                };
                await context.Subscriptions.AddRangeAsync(subscriptions);
                await context.SaveChangesAsync();
            }
        }
    }
}