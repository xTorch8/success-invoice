namespace SuccessInvoice.Domain.Enums;

public enum InvoiceStatus
{
    Draft = 0,
    Sent = 1,
    Paid = 2,
    Overdue = 3,
    Cancelled = 4
}

public enum PageSizePreset
{
    A4 = 0,
    A5 = 1,
    A6 = 2,
    Letter = 3,
    HalfLetter = 4,
    Thermal80mm = 5,
    Thermal58mm = 6,
    Custom = 7
}

public enum PageOrientation
{
    Portrait = 0,
    Landscape = 1
}

public enum SequenceResetFrequency
{
    Never = 0,
    Yearly = 1,
    Monthly = 2,
    Daily = 3
}

public enum SubscriptionStatus
{
    Active = 0,
    Trial = 1,
    PastDue = 2,
    Cancelled = 3,
    Expired = 4
}

