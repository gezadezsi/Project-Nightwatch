using System;

namespace Nightwatch.Core;

public sealed class DataException(string message, Exception? inner = null) : Exception(message, inner);
