namespace RegalElfajr.Api.Domain;

/// <summary>What a group is: a mosque, friends, an area, or something else. Stored as lowercase text.</summary>
public enum GroupKind { Mosque, Friends, Area, Other }

/// <summary>Kind of a message in a member's inbox. Stored as lowercase text.</summary>
public enum MessageKind { Admin, Congrats, Encouragement }
