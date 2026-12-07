using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace LMS.Models.Entities
{
    public abstract class BaseEntity
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        // Audit/lifecycle fields must be controlled by the server, never by a POST body.
        [BindNever]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [BindNever]
        public DateTime? UpdatedAt { get; set; }

        [BindNever]
        public bool IsDeleted { get; set; } = false;

        [BindNever]
        public DateTime? DeletedAt { get; set; }

        [BindNever]
        public string? CreatedBy { get; set; }

        [BindNever]
        public string? UpdatedBy { get; set; }
    }
}