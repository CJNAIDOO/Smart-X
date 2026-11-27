namespace PROG7312_POE_PT1_ST10434031.Models;
public class AttachmentRecord 
{
    public string OriginalName { get; set; } = "";
    //The randomised filename actually used (randomised to avoid filename collisions)
    public string SavedName { get; set; } = "";
    //Timestamp of when the upload happened
    public DateTime UploadedAt { get; set; }         
}

