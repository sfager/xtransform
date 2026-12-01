namespace XTransform.Web.Models;

internal static class SampleData
{
    public const string Xml =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <movies>
          <movie id="m1">
            <title>The Grand Budapest Hotel</title>
            <director>Wes Anderson</director>
            <year>2014</year>
            <genre>Comedy</genre>
            <rating>8.1</rating>
          </movie>
          <movie id="m2">
            <title>Spirited Away</title>
            <director>Hayao Miyazaki</director>
            <year>2001</year>
            <genre>Animation</genre>
            <rating>8.6</rating>
          </movie>
          <movie id="m3">
            <title>Arrival</title>
            <director>Denis Villeneuve</director>
            <year>2016</year>
            <genre>Science fiction</genre>
            <rating>7.9</rating>
          </movie>
        </movies>
        """;

    public const string Xslt =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
          <xsl:output method="html" encoding="UTF-8" indent="yes"/>
          <xsl:template match="/movies">
            <html lang="en">
              <head>
                <meta charset="UTF-8"/>
                <title>Movie Collection</title>
              </head>
              <body>
                <main>
                  <h1>Movie Collection</h1>
                  <table>
                    <thead>
                      <tr><th>Title</th><th>Director</th><th>Year</th><th>Genre</th><th>Rating</th></tr>
                    </thead>
                    <tbody>
                      <xsl:for-each select="movie">
                        <xsl:sort select="title"/>
                        <tr>
                          <td><xsl:value-of select="title"/></td>
                          <td><xsl:value-of select="director"/></td>
                          <td><xsl:value-of select="year"/></td>
                          <td><xsl:value-of select="genre"/></td>
                          <td><xsl:value-of select="rating"/> / 10</td>
                        </tr>
                      </xsl:for-each>
                    </tbody>
                  </table>
                </main>
              </body>
            </html>
          </xsl:template>
        </xsl:stylesheet>
        """;
}
