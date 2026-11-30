using System;

namespace IM.Client.Api;

// The message is shown to the user.
public class ApiException( string message ) : Exception( message ) { }
