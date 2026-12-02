using System.Text;
using ProxyWorld.wit.Imports.wasi.http.v0_2_0;
using ProxyWorld.wit.Imports.wasi.io.v0_2_0;

namespace ProxyWorld.wit.Exports.wasi.http.v0_2_0;

public class IncomingHandlerExportsImpl : IIncomingHandlerExports
{
    public static void Handle(ITypesImports.IncomingRequest request, ITypesImports.ResponseOutparam responseOut)
    {
        byte[] content = "Hello, World!"u8.ToArray();
        List<(string, byte[])> headers =
        [
            ("content-type", "text/plain"u8.ToArray()),
            ("content-length", Encoding.ASCII.GetBytes(content.Length.ToString()))
        ];

        ITypesImports.OutgoingResponse response = new(ITypesImports.Fields.FromList(headers));
        ITypesImports.OutgoingBody body = response.Body();

        ITypesImports.ResponseOutparam.Set(responseOut, Result<ITypesImports.OutgoingResponse, ITypesImports.ErrorCode>.Ok(response));

        // The output stream is a child resource of the body, so it must be dropped
        // before the body is finished, otherwise wasmtime traps with "resource has children".
        using (IStreamsImports.OutputStream stream = body.Write())
        {
            stream.BlockingWriteAndFlush(content);
        }

        ITypesImports.OutgoingBody.Finish(body, null);
    }
}