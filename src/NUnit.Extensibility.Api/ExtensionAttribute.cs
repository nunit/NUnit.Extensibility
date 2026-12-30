// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System;

namespace NUnit.Extensibility
{
    /// <summary>
    /// The ExtensionAttribute is used to identify a class that is intended
    /// to serve as an extension.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple=false, Inherited=false)]
    public class ExtensionAttribute : Attribute
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="NUnit.Engine.Extensibility.ExtensionAttribute"/> class.
        /// </summary>
        public ExtensionAttribute()
        {
            Enabled = true;
        }

        /// <summary>
        /// A unique string identifying the ExtensionPoint for which this Extension is
        /// intended. This is an optional field provided NUnit is able to deduce the
        /// ExtensionPoint from the Type of the extension class.
        /// </summary>
        public string? Path { get; set; }

        /// <summary>
        /// An optional description of what the extension does.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Flag indicating whether the extension is enabled.
        /// </summary>
        /// <value><c>true</c> if enabled; otherwise, <c>false</c>.</value>
        public bool Enabled { get; set; }

        /// <summary>
        /// The minimum assembly version of NUnit.Extensibility required by this
        /// extension, as two to four numbers, such as "4.0". If omitted, it's 4.0,
        /// which is also the lowest value allowed. An extension with a lower or
        /// invalid value is reported as an error and can't run.
        /// </summary>
        public string? ExtensibilityVersion { get; set; }

        /// <summary>
        /// The minimum assembly version of the host required by this extension.
        /// The host may designate an assembly for the version check; otherwise,
        /// the managed entry assembly is used. If the requirement is set, that
        /// assembly must exist and its version must meet the requirement.
        /// If omitted, there is no host version requirement. The value is two
        /// to four numbers, such as "4.0".
        /// An extension with an invalid value is reported as an error and can't run.
        /// </summary>
        /// <remarks>
        /// Leave this out if the extension is intended for more than one host, since
        /// each host has its own version numbers. A host that doesn't meet the
        /// requirement ignores the extension, with only a warning in the log.
        /// </remarks>
        public string? HostVersion { get; set; }
    }
}
