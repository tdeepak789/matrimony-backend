namespace Matrimony.Domain.Members;

public enum Gender { Female = 1, Male = 2 }

public enum MaritalStatus { NeverMarried = 1, Divorced = 2, Widowed = 3 }

/// <summary>Who is creating the profile: for themselves or on behalf of someone else.</summary>
public enum ProfileCreatedFor { Self = 1, Parent = 2, Sibling = 3, Relative = 4, Friend = 5 }
