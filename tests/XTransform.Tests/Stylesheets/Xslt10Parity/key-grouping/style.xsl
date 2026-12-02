<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text"/>
<xsl:key name="by-author" match="book" use="author"/>
<xsl:key name="by-year" match="book" use="@year"/>
<xsl:template match="/"><xsl:for-each select="library/book[count(. | key('by-author', author)[1]) = 1]"><xsl:sort select="author"/><xsl:value-of select="author"/>: <xsl:for-each select="key('by-author', author)"><xsl:value-of select="@id"/><xsl:text> </xsl:text></xsl:for-each><xsl:text>
</xsl:text></xsl:for-each>count=<xsl:value-of select="count(key('by-year','2005'))"/></xsl:template>
</xsl:stylesheet>
