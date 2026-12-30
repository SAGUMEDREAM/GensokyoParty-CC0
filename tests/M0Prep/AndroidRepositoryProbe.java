// SPDX-License-Identifier: CC0-1.0
import java.net.URI;
import javax.net.ssl.HttpsURLConnection;

class AndroidRepositoryProbe {
    public static void main(String[] args) throws Exception {
        URI uri = URI.create("https://dl.google.com/dl/android/maven2/com/android/tools/build/"
            + "aaptcompiler/9.1.1/aaptcompiler-9.1.1.pom");
        HttpsURLConnection connection = (HttpsURLConnection) uri.toURL().openConnection();
        connection.setInstanceFollowRedirects(false);
        connection.setConnectTimeout(15_000);
        connection.setReadTimeout(15_000);
        connection.setRequestMethod("HEAD");
        try {
            int status = connection.getResponseCode();
            System.out.println("HTTP " + status + ", TLS cipher " + connection.getCipherSuite());
            if (status != 200) System.exit(1);
        } finally {
            connection.disconnect();
        }
    }
}
