using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using LMS.Models.Entities;

namespace LMS.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, ApplicationRole, int>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

        public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
        public DbSet<InstructorProfile> InstructorProfiles => Set<InstructorProfile>();
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<Course> Courses => Set<Course>();
        public DbSet<CourseModule> CourseModules => Set<CourseModule>();
        public DbSet<Lesson> Lessons => Set<Lesson>();
        public DbSet<LessonProgress> LessonProgresses => Set<LessonProgress>();
        public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();
        public DbSet<LessonMaterial> LessonMaterials => Set<LessonMaterial>();
        public DbSet<Enrollment> Enrollments => Set<Enrollment>();
        public DbSet<CourseSchedule> CourseSchedules => Set<CourseSchedule>();
        public DbSet<LiveSession> LiveSessions => Set<LiveSession>();
        public DbSet<Attendance> Attendances => Set<Attendance>();
        public DbSet<SessionChat> SessionChats => Set<SessionChat>();
        public DbSet<Exam> Exams => Set<Exam>();
        public DbSet<ExamQuestion> ExamQuestions => Set<ExamQuestion>();
        public DbSet<ExamOption> ExamOptions => Set<ExamOption>();
        public DbSet<ExamAttempt> ExamAttempts => Set<ExamAttempt>();
        public DbSet<ExamAnswer> ExamAnswers => Set<ExamAnswer>();
        public DbSet<Payment> Payments => Set<Payment>();
        public DbSet<Subscription> Subscriptions => Set<Subscription>();
        public DbSet<SubscriptionFeature> SubscriptionFeatures => Set<SubscriptionFeature>();
        public DbSet<UserSubscription> UserSubscriptions => Set<UserSubscription>();
        public DbSet<Installment> Installments => Set<Installment>();
        public DbSet<Certificate> Certificates => Set<Certificate>();
        public DbSet<Notification> Notifications => Set<Notification>();
        public DbSet<Announcement> Announcements => Set<Announcement>();
        public DbSet<AnnouncementRead> AnnouncementReads => Set<AnnouncementRead>();
        public DbSet<CourseReview> CourseReviews => Set<CourseReview>();
        public DbSet<SupervisorProfile> SupervisorProfiles => Set<SupervisorProfile>();
        public DbSet<CourseSupervisor> CourseSupervisors => Set<CourseSupervisor>();
        public DbSet<Assignment> Assignments => Set<Assignment>();
        public DbSet<AssignmentSubmission> AssignmentSubmissions => Set<AssignmentSubmission>();
        public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
        public DbSet<PaymentSettings> PaymentSettings => Set<PaymentSettings>();
        public DbSet<EmailSettings> EmailSettings => Set<EmailSettings>();
        public DbSet<LocalizationSettings> LocalizationSettings => Set<LocalizationSettings>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<ApplicationUser>(entity =>
            {
                entity.Property(e => e.FirstName).HasMaxLength(100);
                entity.Property(e => e.LastName).HasMaxLength(100);
                entity.Property(e => e.AvatarUrl).HasMaxLength(500);
                entity.Property(e => e.Gender).HasMaxLength(20);
                entity.Property(e => e.Address).HasMaxLength(500);
                entity.Property(e => e.NationalId).HasMaxLength(20);
            });

            builder.Entity<ApplicationRole>(entity =>
            {
                entity.Property(e => e.Description).HasMaxLength(500);
            });

            builder.Entity<Category>(entity =>
            {
                entity.Property(e => e.Name).HasMaxLength(100).IsRequired();
                entity.HasOne(e => e.ParentCategory)
                    .WithMany(e => e.SubCategories)
                    .HasForeignKey(e => e.ParentCategoryId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Course>(entity =>
            {
                entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
                entity.HasOne(e => e.Category)
                    .WithMany(e => e.Courses)
                    .HasForeignKey(e => e.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Instructor)
                    .WithMany(e => e.Courses)
                    .HasForeignKey(e => e.InstructorId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CourseModule>(entity =>
            {
                entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Modules)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Lesson>(entity =>
            {
                entity.Property(e => e.Title).HasMaxLength(200).IsRequired();
                entity.HasOne(e => e.Module)
                    .WithMany(e => e.Lessons)
                    .HasForeignKey(e => e.ModuleId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Enrollment>(entity =>
            {
                entity.HasOne(e => e.Student)
                    .WithMany(e => e.Enrollments)
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Enrollments)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => new { e.StudentId, e.CourseId }).IsUnique();
            });

            builder.Entity<LiveSession>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.LiveSessions)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Instructor)
                    .WithMany(e => e.LiveSessions)
                    .HasForeignKey(e => e.InstructorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Supervisor)
                    .WithMany(e => e.LiveSessions)
                    .HasForeignKey(e => e.SupervisorId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<Attendance>(entity =>
            {
                entity.HasOne(e => e.Student)
                    .WithMany(e => e.Attendances)
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.LiveSession)
                    .WithMany(e => e.Attendances)
                    .HasForeignKey(e => e.LiveSessionId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasIndex(e => new { e.StudentId, e.LiveSessionId }).IsUnique();
            });

            builder.Entity<Exam>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Exams)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<ExamQuestion>(entity =>
            {
                entity.HasOne(e => e.Exam)
                    .WithMany(e => e.Questions)
                    .HasForeignKey(e => e.ExamId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<ExamOption>(entity =>
            {
                entity.HasOne(e => e.Question)
                    .WithMany(e => e.Options)
                    .HasForeignKey(e => e.QuestionId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<ExamAttempt>(entity =>
            {
                entity.HasOne(e => e.Exam)
                    .WithMany(e => e.Attempts)
                    .HasForeignKey(e => e.ExamId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Student)
                    .WithMany(e => e.ExamAttempts)
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<ExamAnswer>(entity =>
            {
                entity.HasOne(e => e.Attempt)
                    .WithMany(e => e.Answers)
                    .HasForeignKey(e => e.AttemptId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.Question)
                    .WithMany(e => e.Answers)
                    .HasForeignKey(e => e.QuestionId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Payment>(entity =>
            {
                entity.Property(e => e.PaymentNumber).HasMaxLength(50).IsRequired();
                entity.HasOne(e => e.User)
                    .WithMany(e => e.Payments)
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.Enrollment)
                    .WithMany()
                    .HasForeignKey(e => e.EnrollmentId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<Installment>(entity =>
            {
                entity.HasOne(e => e.Payment)
                    .WithMany()
                    .HasForeignKey(e => e.PaymentId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.PaidPayment)
                    .WithMany()
                    .HasForeignKey(e => e.PaidPaymentId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<Notification>(entity =>
            {
                entity.HasOne(e => e.User)
                    .WithMany(e => e.Notifications)
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Announcement>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Announcements)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<CourseReview>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Reviews)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.ParentReview)
                    .WithMany(e => e.Replies)
                    .HasForeignKey(e => e.ParentReviewId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<Certificate>(entity =>
            {
                entity.Property(e => e.CertificateNumber).HasMaxLength(100).IsRequired();
                entity.HasIndex(e => e.CertificateNumber).IsUnique();
            });

            builder.Entity<CourseMaterial>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Materials)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<LessonProgress>(entity =>
            {
                entity.HasOne(e => e.Enrollment)
                    .WithMany(e => e.LessonProgresses)
                    .HasForeignKey(e => e.EnrollmentId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.Lesson)
                    .WithMany(e => e.LessonProgresses)
                    .HasForeignKey(e => e.LessonId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => new { e.EnrollmentId, e.LessonId }).IsUnique();
            });

            builder.Entity<SupervisorProfile>(entity =>
            {
                entity.HasOne(e => e.User)
                    .WithMany()
                    .HasForeignKey(e => e.UserId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            builder.Entity<CourseSupervisor>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany(e => e.Supervisors)
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.Supervisor)
                    .WithMany(e => e.CourseAssignments)
                    .HasForeignKey(e => e.SupervisorId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasIndex(e => new { e.CourseId, e.SupervisorId }).IsUnique();
            });

            builder.Entity<Assignment>(entity =>
            {
                entity.HasOne(e => e.Course)
                    .WithMany()
                    .HasForeignKey(e => e.CourseId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.CreatedByInstructor)
                    .WithMany()
                    .HasForeignKey(e => e.CreatedByInstructorId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            builder.Entity<AssignmentSubmission>(entity =>
            {
                entity.HasOne(e => e.Assignment)
                    .WithMany(e => e.Submissions)
                    .HasForeignKey(e => e.AssignmentId)
                    .OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(e => e.Student)
                    .WithMany()
                    .HasForeignKey(e => e.StudentId)
                    .OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(e => e.GradedByInstructor)
                    .WithMany()
                    .HasForeignKey(e => e.GradedByInstructorId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // A single-row settings table (only one record, Id = 1)
            builder.Entity<SiteSettings>(entity =>
            {
                entity.Property(e => e.SiteNameAr).HasMaxLength(200).IsRequired();
                entity.Property(e => e.SiteNameEn).HasMaxLength(200);
                entity.Property(e => e.SiteDescription).HasMaxLength(1000);
                entity.Property(e => e.ContactEmail).HasMaxLength(200);
                entity.Property(e => e.ContactPhone).HasMaxLength(50);
                entity.Property(e => e.Address).HasMaxLength(500);
                entity.Property(e => e.FacebookUrl).HasMaxLength(500);
                entity.Property(e => e.TwitterUrl).HasMaxLength(500);
                entity.Property(e => e.LinkedInUrl).HasMaxLength(500);
                entity.Property(e => e.LogoUrl).HasMaxLength(500);
                entity.Property(e => e.FaviconUrl).HasMaxLength(500);
            });

            // Single-row settings tables (only one record each)
            builder.Entity<PaymentSettings>(entity =>
            {
                entity.Property(e => e.InstapayAccount).HasMaxLength(50);
                entity.Property(e => e.InstapayAccountName).HasMaxLength(200);
                entity.Property(e => e.VodafoneCashPhone).HasMaxLength(50);
                entity.Property(e => e.FawryMerchantCode).HasMaxLength(100);
                entity.Property(e => e.PaymobIframeId).HasMaxLength(100);
                entity.Property(e => e.StripePublishableKey).HasMaxLength(200);
                entity.Property(e => e.PlatformFee).HasColumnType("decimal(18,2)");
                entity.Property(e => e.MinWithdrawal).HasColumnType("decimal(18,2)");
            });

            builder.Entity<EmailSettings>(entity =>
            {
                entity.Property(e => e.SmtpHost).HasMaxLength(200);
                entity.Property(e => e.SmtpEmail).HasMaxLength(200);
            });

            builder.Entity<LocalizationSettings>(entity =>
            {
                entity.Property(e => e.DefaultLanguage).HasMaxLength(10);
                entity.Property(e => e.Timezone).HasMaxLength(50);
                entity.Property(e => e.Direction).HasMaxLength(10);
                entity.Property(e => e.DateFormat).HasMaxLength(20);
                entity.Property(e => e.TimeFormat).HasMaxLength(10);
                entity.Property(e => e.Currency).HasMaxLength(10);
            });
        }
    }
}