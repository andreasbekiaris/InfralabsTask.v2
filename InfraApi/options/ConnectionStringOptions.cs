
using System.ComponentModel.DataAnnotations;
namespace InfraApi.Options;
public class ConnectionStringOptions
{
    [Required]
    public string DefaultConnection { get; set; } = "";
}