using System;
using Amazon.S3.Model;

class Program {
    static void Main() {
        var req = new GetPreSignedUrlRequest();
        var props = req.GetType().GetProperties();
        foreach (var p in props) {
            Console.WriteLine(p.Name);
        }
    }
}
