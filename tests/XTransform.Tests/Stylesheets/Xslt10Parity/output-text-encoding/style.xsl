<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="text" encoding="UTF-8"/>
<xsl:template match="/"><xsl:for-each select="library/book"><xsl:value-of select="title"/><xsl:text>&#9;</xsl:text></xsl:for-each>&lt;&amp;&#233;&#x20AC;</xsl:template>
</xsl:stylesheet>
