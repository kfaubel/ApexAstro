using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ApexAstro.Core
{
    /// <summary>
    /// Utility functions for FITS file operations and astronomical metadata processing.
    /// Provides enhanced functionality for working with FITS files beyond basic parsing.
    /// </summary>
    public static class FitsUtilities
    {
        private static readonly HashSet<string> RightAscensionKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RA", "OBJCTRA", "TELRA", "CRVAL1"
        };

        private static readonly HashSet<string> DeclinationKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "DEC", "OBJCTDEC", "TELDEC", "CRVAL2"
        };

        /// <summary>
        /// Check if a file is a FITS file by examining the header
        /// </summary>
        public static bool IsFitsFile(string filePath)
        {
            if (!File.Exists(filePath))
                return false;

            try
            {
                using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read);
                var buffer = new byte[80];
                
                if (fileStream.Read(buffer, 0, 80) == 80)
                {
                    var firstCard = System.Text.Encoding.ASCII.GetString(buffer);
                    return firstCard.StartsWith("SIMPLE  =") || firstCard.StartsWith("XTENSION=");
                }
            }
            catch
            {
                // If we can't read the file, assume it's not a FITS file
            }

            return false;
        }

        /// <summary>
        /// Validate FITS data structure in memory
        /// </summary>
        public static bool IsFitsData(byte[] buffer)
        {
            if (buffer == null || buffer.Length < 80)
                return false;

            var firstCard = System.Text.Encoding.ASCII.GetString(buffer, 0, 80);
            return firstCard.StartsWith("SIMPLE  =") || firstCard.StartsWith("XTENSION=");
        }

        /// <summary>
        /// Calculate basic image statistics from pixel data
        /// </summary>
        public static Dictionary<string, double> CalculateImageStatistics(byte[] pixels)
        {
            if (pixels == null || pixels.Length == 0)
                return new Dictionary<string, double>();

            var stats = new Dictionary<string, double>();
            
            // Calculate basic statistics
            double sum = 0;
            byte min = byte.MaxValue;
            byte max = byte.MinValue;
            
            foreach (byte pixel in pixels)
            {
                sum += pixel;
                if (pixel < min) min = pixel;
                if (pixel > max) max = pixel;
            }
            
            stats["Count"] = pixels.Length;
            stats["Sum"] = sum;
            stats["Mean"] = sum / pixels.Length;
            stats["Min"] = min;
            stats["Max"] = max;
            
            // Calculate standard deviation
            double sumSquaredDiffs = 0;
            double mean = stats["Mean"];
            foreach (byte pixel in pixels)
            {
                double diff = pixel - mean;
                sumSquaredDiffs += diff * diff;
            }
            
            stats["StdDev"] = Math.Sqrt(sumSquaredDiffs / pixels.Length);
            
            return stats;
        }

        /// <summary>
        /// Extract common astronomical metadata from FITS headers
        /// </summary>
        public static Dictionary<string, object> ExtractAstronomicalMetadata(Dictionary<string, object> headers)
        {
            var metadata = new Dictionary<string, object>();
            
            // Common astronomical keywords to extract
            var astroKeywords = new[]
            {
                "OBJECT",     // Object name
                "FILTER",     // Filter used
                "EXPTIME",    // Exposure time
                "CCD-TEMP",   // CCD temperature
                "GAIN",       // CCD gain
                "OFFSET",     // CCD offset
                "BINNING",    // Binning factor
                "XBINNING",   // X binning
                "YBINNING",   // Y binning
                "IMAGETYP",   // Image type (Light, Dark, Bias, Flat)
                "FRAME",      // Frame type
                "DATE-OBS",   // Observation date
                "TIME-OBS",   // Observation time
                "JD",         // Julian date
                "AIRMASS",    // Airmass
                "FOCPOS",     // Focuser position
                "ROTANG",     // Rotator angle
                "PIER-SIDE",  // Pier side
                "RA",         // Right ascension
                "DEC",        // Declination
                "EQUINOX",    // Coordinate equinox
                "RADECSYS",   // Coordinate system
                "CTYPE1",     // WCS coordinate type 1
                "CTYPE2",     // WCS coordinate type 2
                "CRVAL1",     // WCS reference value 1
                "CRVAL2",     // WCS reference value 2
                "CRPIX1",     // WCS reference pixel 1
                "CRPIX2",     // WCS reference pixel 2
                "CDELT1",     // WCS pixel scale 1
                "CDELT2",     // WCS pixel scale 2
                "INSTRUME",   // Instrument name
                "TELESCOP",   // Telescope name
                "OBSERVER",   // Observer name
                "NOTES",      // Observation notes
                "WEATHER",    // Weather conditions
                "SEEING",     // Seeing conditions
                "MOONPH",     // Moon phase
                "SKYLEVEL",   // Sky level
                "FWHM",       // Full width half maximum
                "ECCENTRICITY", // Star eccentricity
                "PEAKSTAR",   // Peak star value
                "MEDIANSTAR", // Median star value
            };

            foreach (var keyword in astroKeywords)
            {
                if (headers.TryGetValue(keyword, out var value))
                {
                    metadata[keyword] = value;
                }
            }

            return metadata;
        }

        /// <summary>
        /// Get format information from FITS headers
        /// </summary>
        public static Dictionary<string, object> GetFormatInfo(Dictionary<string, object> headers)
        {
            var formatInfo = new Dictionary<string, object>();

            // Basic format information
            if (headers.TryGetValue("BITPIX", out var bitpix))
                formatInfo["BitPix"] = bitpix;
            
            if (headers.TryGetValue("NAXIS", out var naxis))
                formatInfo["Dimensions"] = naxis;
            
            if (headers.TryGetValue("NAXIS1", out var naxis1))
                formatInfo["Width"] = naxis1;
            
            if (headers.TryGetValue("NAXIS2", out var naxis2))
                formatInfo["Height"] = naxis2;

            if (headers.TryGetValue("BZERO", out var bzero))
                formatInfo["BZero"] = bzero;
            
            if (headers.TryGetValue("BSCALE", out var bscale))
                formatInfo["BScale"] = bscale;

            // Calculate data type description
            if (formatInfo.TryGetValue("BitPix", out var bitpixValue))
            {
                var bitpixInt = Convert.ToInt32(bitpixValue);
                formatInfo["DataType"] = GetDataTypeDescription(bitpixInt);
            }

            return formatInfo;
        }

        /// <summary>
        /// Format a FITS header value for display
        /// </summary>
        public static string FormatHeaderValue(object value)
        {
            if (value == null)
                return "";

            return value switch
            {
                bool b => b ? "T" : "F",
                double d => FormatNumber(d),
                float f => FormatNumber(f),
                int i => i.ToString(),
                long l => l.ToString(),
                string s => s.Trim(),
                _ => value.ToString()?.Trim() ?? ""
            };
        }

        /// <summary>
        /// Format a FITS header value for display with keyword-specific formatting rules.
        /// Applies RA/Dec degree-to-sexagesimal conversion for known coordinate keywords,
        /// and rounds temperature values to whole numbers.
        /// </summary>
        public static string FormatHeaderValue(string keyword, object value)
        {
            // Special case: temperature keywords should be rounded to whole numbers
            if (!string.IsNullOrWhiteSpace(keyword) &&
                (keyword.Equals("CCD-TEMP", StringComparison.OrdinalIgnoreCase) ||
                 keyword.Equals("CCD_TEMP", StringComparison.OrdinalIgnoreCase) ||
                 keyword.Equals("CCD_TIME", StringComparison.OrdinalIgnoreCase) ||
                 keyword.Equals("TEMP", StringComparison.OrdinalIgnoreCase)))
            {
                if (TryParseNumeric(value, out var numericValue))
                {
                    var rounded = Math.Round(numericValue);
                    // Ensure -0 displays as 0
                    if (rounded == 0)
                    {
                        rounded = Math.Abs(rounded);
                    }
                    return rounded.ToString();
                }
            }

            var fallback = FormatHeaderValue(value);
            return FormatCoordinateKeywordValue(keyword, value, fallback);
        }

        /// <summary>
        /// Applies RA/Dec degree-to-sexagesimal conversion for known coordinate keywords.
        /// Returns <paramref name="fallbackFormattedValue"/> when keyword is not a coordinate
        /// keyword or when the value cannot be parsed as degrees.
        /// </summary>
        public static string FormatCoordinateKeywordValue(string keyword, object value, string fallbackFormattedValue)
        {
            if (string.IsNullOrWhiteSpace(keyword) || value == null)
                return fallbackFormattedValue;

            if (!TryParseDegrees(value, out var degrees))
                return fallbackFormattedValue;

            if (RightAscensionKeywords.Contains(keyword))
                return FormatRightAscensionFromDegrees(degrees);

            if (DeclinationKeywords.Contains(keyword))
                return FormatDeclinationFromDegrees(degrees);

            return fallbackFormattedValue;
        }

        /// <summary>
        /// Format a numeric value, showing integers without decimal point and 
        /// floating point values rounded to 5 decimal places
        /// </summary>
        private static string FormatNumber(double value)
        {
            var rounded = Math.Round(value, 5);
            
            // If the rounded value equals its integer conversion, it's a whole number
            if (rounded == Math.Floor(rounded))
            {
                return ((long)rounded).ToString();
            }
            
            return rounded.ToString("G");
        }

        private static bool TryParseDegrees(object value, out double degrees)
        {
            switch (value)
            {
                case double d when double.IsFinite(d):
                    degrees = d;
                    return true;
                case float f when float.IsFinite(f):
                    degrees = f;
                    return true;
                case int i:
                    degrees = i;
                    return true;
                case long l:
                    degrees = l;
                    return true;
                case string s:
                    return double.TryParse(s.Trim(), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out degrees);
                default:
                    degrees = 0;
                    return false;
            }
        }

        private static bool TryParseNumeric(object value, out double numeric)
        {
            switch (value)
            {
                case double d when double.IsFinite(d):
                    numeric = d;
                    return true;
                case float f when float.IsFinite(f):
                    numeric = f;
                    return true;
                case int i:
                    numeric = i;
                    return true;
                case long l:
                    numeric = l;
                    return true;
                case string s:
                    return double.TryParse(s.Trim(), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out numeric);
                default:
                    numeric = 0;
                    return false;
            }
        }

        private static string FormatRightAscensionFromDegrees(double degrees)
        {
            var normalizedDegrees = ((degrees % 360.0) + 360.0) % 360.0;
            var totalSeconds = normalizedDegrees * 240.0; // 360deg == 24h == 86400s

            var hours = (int)(totalSeconds / 3600.0);
            totalSeconds -= hours * 3600.0;

            var minutes = (int)(totalSeconds / 60.0);
            var seconds = totalSeconds - (minutes * 60.0);

            seconds = Math.Round(seconds, 0, MidpointRounding.AwayFromZero);
            if (seconds >= 60.0)
            {
                seconds = 0.0;
                minutes++;
            }

            if (minutes >= 60)
            {
                minutes = 0;
                hours = (hours + 1) % 24;
            }

            return $"{hours:00}:{minutes:00}:{(int)seconds:00}";
        }

        private static string FormatDeclinationFromDegrees(double degrees)
        {
            var sign = degrees < 0 ? "-" : "+";
            var absoluteDegrees = Math.Abs(degrees);
            var totalArcSeconds = absoluteDegrees * 3600.0;

            var deg = (int)(totalArcSeconds / 3600.0);
            totalArcSeconds -= deg * 3600.0;

            var arcMinutes = (int)(totalArcSeconds / 60.0);
            var arcSeconds = totalArcSeconds - (arcMinutes * 60.0);

            arcSeconds = Math.Round(arcSeconds, 0, MidpointRounding.AwayFromZero);
            if (arcSeconds >= 60.0)
            {
                arcSeconds = 0.0;
                arcMinutes++;
            }

            if (arcMinutes >= 60)
            {
                arcMinutes = 0;
                deg++;
            }

            return $"{sign}{deg:00}:{arcMinutes:00}:{(int)arcSeconds:00}";
        }

        /// <summary>
        /// Get a description of the FITS data type from BITPIX value
        /// </summary>
        private static string GetDataTypeDescription(int bitpix)
        {
            return bitpix switch
            {
                8 => "8-bit unsigned integer",
                16 => "16-bit signed integer",
                32 => "32-bit signed integer",
                -32 => "32-bit floating point",
                -64 => "64-bit floating point",
                _ => $"Unknown (BITPIX={bitpix})"
            };
        }

        /// <summary>
        /// Extract World Coordinate System (WCS) information from headers
        /// </summary>
        public static Dictionary<string, object> ExtractWcsInfo(Dictionary<string, object> headers)
        {
            var wcsInfo = new Dictionary<string, object>();

            // WCS keywords
            var wcsKeywords = new[]
            {
                "CTYPE1", "CTYPE2",   // Coordinate types
                "CRVAL1", "CRVAL2",   // Reference values
                "CRPIX1", "CRPIX2",   // Reference pixels
                "CDELT1", "CDELT2",   // Pixel scales
                "CROTA1", "CROTA2",   // Rotation angles
                "CD1_1", "CD1_2",     // Transformation matrix
                "CD2_1", "CD2_2",
                "PC1_1", "PC1_2",     // Principal components
                "PC2_1", "PC2_2",
                "EQUINOX", "RADECSYS", // Coordinate system info
                "EPOCH"               // Coordinate epoch
            };

            foreach (var keyword in wcsKeywords)
            {
                if (headers.TryGetValue(keyword, out var value))
                {
                    wcsInfo[keyword] = value;
                }
            }

            return wcsInfo;
        }

        /// <summary>
        /// Validate FITS header structure and required keywords
        /// </summary>
        public static List<string> ValidateFitsHeader(Dictionary<string, object> headers)
        {
            var issues = new List<string>();

            // Check required keywords
            var requiredKeywords = new[] { "SIMPLE", "BITPIX", "NAXIS" };
            
            foreach (var keyword in requiredKeywords)
            {
                if (!headers.ContainsKey(keyword))
                {
                    issues.Add($"Missing required keyword: {keyword}");
                }
            }

            // Validate SIMPLE keyword
            if (headers.TryGetValue("SIMPLE", out var simple))
            {
                if (simple is bool simpleBool && !simpleBool)
                {
                    issues.Add("SIMPLE keyword is not True");
                }
                else if (simple is string simpleStr && !simpleStr.Equals("T", StringComparison.OrdinalIgnoreCase))
                {
                    issues.Add("SIMPLE keyword is not True");
                }
            }

            // Validate BITPIX
            if (headers.TryGetValue("BITPIX", out var bitpix))
            {
                var bitpixInt = Convert.ToInt32(bitpix);
                var validBitpix = new[] { 8, 16, 32, -32, -64 };
                if (!validBitpix.Contains(bitpixInt))
                {
                    issues.Add($"Invalid BITPIX value: {bitpixInt}");
                }
            }

            // Validate NAXIS
            if (headers.TryGetValue("NAXIS", out var naxis))
            {
                var naxisInt = Convert.ToInt32(naxis);
                if (naxisInt < 0)
                {
                    issues.Add($"Invalid NAXIS value: {naxisInt}");
                }

                // Check for corresponding NAXISn keywords
                for (int i = 1; i <= naxisInt; i++)
                {
                    if (!headers.ContainsKey($"NAXIS{i}"))
                    {
                        issues.Add($"Missing NAXIS{i} keyword");
                    }
                }
            }

            return issues;
        }
    }
}