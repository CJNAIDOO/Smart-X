namespace PROG7312_POE_PT1_ST10434031.Models;

public class PowerReading
{
    //Raw wattage reading for this meter
    public int Reading { get; set; } 

    public static PowerReading operator +(PowerReading a, PowerReading b)
    {
        //Add the two wattage values together and return a new PowerReading.
        int total = a.Reading + b.Reading;
        return new PowerReading { Reading = total };
    }

    public static PowerReading operator -(PowerReading a, PowerReading b)
    {
        //Subtract b's wattage from a's, but never go below zero, as a negative wattage delta wouldn't make sense here.
        int difference = a.Reading - b.Reading;
        if (difference < 0)
        {
            difference = 0;
        }
        return new PowerReading { Reading = difference };
    }

    public static bool operator >(PowerReading a, PowerReading b)
    {
        //True if a is drawing more power than b.
        return a.Reading > b.Reading;
    }

    public static bool operator <(PowerReading a, PowerReading b)
    {
        //True if a is drawing less power than b.
        return a.Reading < b.Reading;
    }

    public static bool operator >=(PowerReading a, PowerReading b)
    {       
        //True if a is drawing more or equal power than b.
        return a.Reading >= b.Reading;
    }

    public static bool operator <=(PowerReading a, PowerReading b)
    {
        //True if a is drawing less or equal power than b.
        return a.Reading <= b.Reading;
    }

    public static bool operator ==(PowerReading a, PowerReading b)
    {
        //True if both meters have exactly the same wattage.
        return a.Reading == b.Reading;
    }

    public static bool operator !=(PowerReading a, PowerReading b)
    {
        //The opposite of ==.
        return !(a == b);
    }
}